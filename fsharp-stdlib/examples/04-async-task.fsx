// Async vs Task: cold/hot, cancellation, bounded concurrency, agents.
//   dotnet fsi 04-async-task.fsx
//
// Runs on FSharp.Core 10.1 (this repo's pin) and also on FSharp.Core 8, where noted.
// VERIFIED gating: Async.map/bind/result/catch/catchWith/ignore/empty, the same on
// Task, plus Async.Await and Async.RunSynchronouslyImmediate, are [Core 10] -- they
// do NOT exist on Core 8 even though Microsoft documents them under F# 11.
// Still [Core 11] and absent here: Async/Task.parallelLimit, Async.StartTaskImmediate,
// Task.startAsyncImmediate, the ValueTask module, print/printn.

// FS3511: a `task { }` whose body calls our kprintf-based `log` cannot be compiled to
// a static state machine and falls back to a slower dynamic one. Fine for a demo;
// in production code keep task bodies free of non-inlinable closures on hot paths.
#nowarn "3511"

open System
open System.Diagnostics
open System.Threading
open System.Threading.Tasks

let clock = Stopwatch.StartNew()
let log fmt = Printf.kprintf (fun s -> printfn "[%5dms] %s" clock.ElapsedMilliseconds s) fmt

// ---------- COLD vs HOT: the difference that matters ----------

printfn "--- cold (async) vs hot (task) ---"

let coldWork =
    async {
        log "  async body ran"
        return 1
    }
log "async value built — nothing ran yet"

let hotWork =
    task {
        log "  task body ran"
        return 1
    }
log "task value built — body ALREADY ran"

log "running the async twice: %A, %A"
    (Async.RunSynchronously coldWork)
    (Async.RunSynchronously coldWork)       // a description can be re-run
log "awaiting the task twice gives the cached result: %d, %d" hotWork.Result hotWork.Result

// ---------- fan-out, bounded ----------

printfn "\n--- bounded fan-out ---"

let fetch (id: int) =
    async {
        do! Async.Sleep 60
        return id * id
    }

// Unbounded: every workflow starts at once (exhausts connections at scale)
let unbounded = [ 1..8 ] |> List.map fetch |> Async.Parallel |> Async.RunSynchronously
log "Async.Parallel unbounded -> %A" unbounded

// Bounded, F# 6+: the maxDegreeOfParallelism overload
let bounded =
    Async.Parallel([ 1..8 ] |> List.map fetch, maxDegreeOfParallelism = 2)
    |> Async.RunSynchronously
log "Async.Parallel (limit 2) -> %A" bounded
// [Core 11] only (absent on 10.1 -- verified):
//   [1..8] |> List.map fetch |> Async.parallelLimit 2

// Task fan-out needs FACTORIES, not started tasks.
let fetchTask (id: int) (ct: CancellationToken) =
    task {
        do! Task.Delay(60, ct)
        return id * id
    }

/// Pre-Core-11 bounded task fan-out with a semaphore.
let parallelLimit (limit: int) (ct: CancellationToken) (factories: (CancellationToken -> Task<'T>) seq) =
    task {
        use gate = new SemaphoreSlim(limit)
        let started =
            factories
            |> Seq.map (fun factory ->
                task {
                    do! gate.WaitAsync ct
                    try return! factory ct
                    finally gate.Release() |> ignore
                })
            |> Seq.toArray
        return! Task.WhenAll started          // results stay in input order
    }

let taskResults =
    parallelLimit 2 CancellationToken.None ([ 1..8 ] |> List.map fetchTask)
    |> fun t -> t.Result
log "semaphore-bounded tasks  -> %A" taskResults
// [Core 11] only (absent on 10.1 -- verified):
//   [1..8] |> List.map fetchTask |> Task.parallelLimit 2 ct

// ---------- cancellation ----------

printfn "\n--- cancellation ---"

// async: the token is AMBIENT — read it with Async.CancellationToken, no plumbing
let cancellableAsync =
    async {
        let! ct = Async.CancellationToken
        log "  async sees token, canCancel=%b" ct.CanBeCanceled
        for i in 1..10 do
            do! Async.Sleep 30                 // cancellation is checked at each bind
            if i = 2 then log "  async still going (i=%d)" i
        return "finished"
    }

let cts = new CancellationTokenSource 100
let cancelled =
    try Async.RunSynchronously(cancellableAsync, cancellationToken = cts.Token)
    with :? OperationCanceledException -> "cancelled"
log "async result: %s" cancelled

// Compensation on cancel
Async.RunSynchronously(
    async {
        use! _compensation = Async.OnCancel(fun () -> log "  OnCancel compensation ran")
        do! Async.Sleep 20
    })

// task: NO ambient token — you must accept and pass one explicitly
let cancellableTask (ct: CancellationToken) =
    task {
        for _ in 1..10 do
            do! Task.Delay(30, ct)             // the token has to reach every call
        return "finished"
    }

let cts2 = new CancellationTokenSource 100
let taskOutcome =
    try (cancellableTask cts2.Token).Result
    with :? AggregateException as ex when (ex.InnerException :? TaskCanceledException) -> "cancelled"
log "task result:  %s" taskOutcome

// ---------- errors ----------

printfn "\n--- error handling ---"

// NB: the annotation is required — `async { return failwith "boom" }` is generic
// in its result, and the value restriction rejects a generic non-function value.
let failing : Async<int> = async { return failwith "boom" }

// Async.Catch returns Choice (capital C). [Core 10] Async.catch returns Result.
match Async.RunSynchronously(Async.Catch failing) with
| Choice1Of2 v -> log "ok %A" v
| Choice2Of2 ex -> log "Async.Catch -> %s" ex.Message

let ofChoice = function Choice1Of2 v -> Ok v | Choice2Of2 (e: exn) -> Error e.Message
log "as Result -> %A" (Async.RunSynchronously(Async.Catch failing) |> ofChoice)

// Async.AwaitTask WRAPS failures in AggregateException — this bites.
let faultedTask () : Task<int> =
    task { return raise (IO.FileNotFoundException "missing.txt") }

let awaited =
    async {
        try
            let! v = Async.AwaitTask(faultedTask ())
            return Ok v
        with
        | :? IO.FileNotFoundException -> return Error "caught directly"
        | ex -> return Error (sprintf "caught as %s" (ex.GetType().Name))
    }
    |> Async.RunSynchronously
log "AwaitTask -> %A" awaited
// [Core 10] Async.Await propagates the single underlying exception instead,
// so `with :? FileNotFoundException` fires as written -- demonstrated below.

// Async.Start gives you NO WAY TO OBSERVE a failure: the exception is raised on a
// thread-pool thread with no handler. VERIFIED on .NET 8 and .NET 10: that is an
// *unhandled* exception and it TERMINATES THE PROCESS — not "silently swallowed".
// Uncomment to watch this script die:
//   Async.Start(async { failwith "nobody is listening" })
//   Thread.Sleep 50

// Observe it instead, with explicit continuations...
Async.StartWithContinuations(
    failing,
    (fun v -> log "continuation ok %d" v),
    (fun ex -> log "StartWithContinuations caught: %s" ex.Message),
    (fun _ -> log "cancelled"))
Thread.Sleep 50

// ...or by keeping a Task you actually await.
let observed = Async.StartAsTask(Async.Catch failing)
log "StartAsTask + Catch -> %A" (observed.Result |> ofChoice)

// ---------- transformation without a CE ----------

printfn "\n--- [Core 10] Async/Task transformation helpers (no CE needed) ---"
// These are REAL on FSharp.Core 10.1 -- seven statics each on the Async and Task
// modules: Bind, Catch, CatchWith, Ignore, Map, Result, get_Empty.
log "Async.result |> Async.map   -> %d" (Async.result 20 |> Async.map ((*) 2) |> Async.RunSynchronously)
log "Async.bind                  -> %d" (Async.result 20 |> Async.bind (fun x -> Async.result (x + 1)) |> Async.RunSynchronously)
log "Async.catch (ok)            -> %A" (Async.result 1 |> Async.catch |> Async.RunSynchronously)
log "Async.catch (fail) -> Result -> %A"
    (failing |> Async.catch |> Async.RunSynchronously |> Result.mapError (fun e -> e.Message))
log "Async.catchWith (fallback)  -> %d" (failing |> Async.catchWith (fun _ -> -1) |> Async.RunSynchronously)
log "Task.map |> Task.catch      -> %A" ((Task.result 21 |> Task.map ((*) 2) |> Task.catch).Result)
log "Async.RunSynchronouslyImmediate -> %d" (Async.RunSynchronouslyImmediate (Async.result 5))

// Async.catch returns Result; the capitalized Async.Catch returns Choice. Same data,
// different shape -- the lowercase one is what you want in new code.

printfn "\n--- [Core 10] Async.Await does NOT wrap in AggregateException ---"
let awaitedDirect =
    async {
        try
            let! v = Async.Await (faultedTask ())      // vs Async.AwaitTask above
            return Ok v
        with
        | :? IO.FileNotFoundException -> return Error "caught FileNotFoundException DIRECTLY"
        | ex -> return Error (sprintf "caught as %s" (ex.GetType().Name))
    }
    |> Async.RunSynchronously
log "Async.Await -> %A" awaitedDirect
log "(compare with the Async.AwaitTask line above, which yields AggregateException)"

// ---------- MailboxProcessor ----------

printfn "\n--- MailboxProcessor (actor) ---"

type Msg =
    | Add of int
    | Get of AsyncReplyChannel<int>

let agent =
    MailboxProcessor.Start(fun inbox ->
        let rec loop total =
            async {
                match! inbox.Receive() with
                | Add n -> return! loop (total + n)
                | Get reply ->
                    reply.Reply total
                    return! loop total
            }
        loop 0)

for n in 1..5 do agent.Post(Add n)
log "agent total = %d (queue %d)" (agent.PostAndReply Get) agent.CurrentQueueLength

// Exceptions terminate the agent — subscribe to Error
let fragile = MailboxProcessor.Start(fun inbox -> async { let! () = inbox.Receive() in failwith "agent died" })
fragile.Error.Add(fun ex -> log "agent Error event: %s" ex.Message)
fragile.Post()
Thread.Sleep 50

log "done"
