// Async vs Task: cold/hot, cancellation, bounded concurrency, agents.
//   dotnet fsi 04-async-task.fsx
//
// Everything here runs on FSharp.Core 8. FSharp.Core 11 additions
// (Async.Await, Task.parallelLimit, Async.catch, Task.map, …) are shown
// in comments where they would replace the hand-rolled version.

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
// [Core 11]: [1..8] |> List.map fetch |> Async.parallelLimit 2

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
// [Core 11]: [1..8] |> List.map fetchTask |> Task.parallelLimit 2 ct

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

// Async.Catch returns Choice (capital C). [Core 11] Async.catch returns Result.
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
// [Core 11] Async.Await propagates the single underlying exception instead,
// so `with :? FileNotFoundException` fires as written.

// Async.Start gives you NO WAY TO OBSERVE a failure: the exception is raised on a
// thread-pool thread with no handler. VERIFIED on .NET 8: that is an *unhandled*
// exception and it TERMINATES THE PROCESS — it is not "silently swallowed".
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

printfn "\n--- map/bind helpers ---"
// [Core 11] ships Async.map/bind/result/catch. Pre-11, two lines each:
module Async =
    let map f computation = async { let! v = computation in return f v }
    let bind f computation = async { let! v = computation in return! f v }
    let result v = async { return v }

log "Async.map -> %d" (Async.result 20 |> Async.map ((*) 2) |> Async.RunSynchronously)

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
