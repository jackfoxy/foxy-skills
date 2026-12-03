# Async, Task, ValueTask, MailboxProcessor

## `Async<'T>` vs `Task<'T>` — the one difference that matters

| | `Async<'T>` | `Task<'T>` |
|:--|:--|:--|
| Start semantics | **cold** — a description; nothing runs until started | **hot** — already running when you hold it |
| Reuse | run the same value many times | one result, cached |
| Cancellation | **implicit ambient token** threaded through the workflow | explicit `CancellationToken` parameter everywhere |
| Interop | F#-native | the .NET lingua franca |
| Allocation | more | less; `ValueTask` less still |

Consequences:
- `let a = async { … }` runs nothing. `let t = task { … }` has already begun.
- Retry/parallelism helpers over `Async` can take the workflow directly; the same helpers over `Task` need a **factory** (`CancellationToken -> Task<'T>`), because a started task cannot be throttled.
- Use `async` for F#-internal composition; use `task` at .NET boundaries, ASP.NET handlers, and hot paths.

## `Async` module — classic surface

**Running**

| Function | Notes |
|:--|:--|
| `Async.RunSynchronously (comp, ?timeout, ?cancellationToken)` | blocks on a foreground thread; forbidden on UI/request threads |
| `Async.RunSynchronouslyImmediate (comp, ?cancellationToken)` `[Core 10]` | starts on the *calling* thread, blocks; no timeout parameter |
| `Async.Start (comp, ?cancellationToken)` | fire-and-forget on the thread pool; **no way to observe failure** — see the pitfall below |
| `Async.StartImmediate` | starts on the current thread until first suspension |
| `Async.StartAsTask (comp, ?taskCreationOptions, ?cancellationToken)` | → `Task<'T>` |
| `Async.StartImmediateAsTask` | → `Task<'T>`, current-thread start |
| `Async.StartChild (comp, ?millisecondsTimeout)` | → `Async<Async<'T>>`; shares the parent's cancellation |
| `Async.StartChildAsTask (comp, ?taskCreationOptions)` `[Core 10]` | → `Async<Task<'T>>` |
| `Async.StartWithContinuations (comp, onSuccess, onError, onCancel, ?ct)` | manual continuations |

**Combining**

| Function | Signature / behaviour |
|:--|:--|
| `Async.Parallel` | `seq<Async<'T>> * ?maxDegreeOfParallelism -> Async<'T[]>`; fork-join, results in input order |
| `Async.Sequential` | `seq<Async<'T>> -> Async<'T[]>` |
| `Async.Choice` | `seq<Async<'T option>> -> Async<'T option>`; first `Some` wins, cancels the rest |
| `Async.parallelLimit` `[Core 11]` | `int -> seq<Async<'T>> -> Async<'T[]>` |
| `Async.parallelDoLimit` `[Core 11]` | `int -> seq<Async<unit>> -> Async<unit>` |
| `Async.sequentialDo` `[Core 11]` | `seq<Async<unit>> -> Async<unit>` |
| `Async.Ignore` | `Async<'T> -> Async<unit>` |
| `Async.Sleep` | `int` ms or `TimeSpan` |

**Awaiting .NET**

| Function | Notes |
|:--|:--|
| `Async.AwaitTask` | `Task<'T> -> Async<'T>`; wraps failures in `AggregateException` |
| `Async.Await` `[Core 10]` | `Task<'T>`/`Task`/`ValueTask<'T>`/`ValueTask`/task-like → `Async<_>`; propagates the **single underlying** exception |
| `Async.StartTaskImmediate` `[Core 11]` | `(CancellationToken -> Task<'T>) -> Async<'T>` — passes the workflow's own token into the factory; **absent on 10.1** |
| `Async.AwaitWaitHandle` / `AwaitIAsyncResult` / `AwaitEvent` | legacy interop |
| `Async.FromContinuations` | wrap a callback API |
| `Async.AsBeginEnd` | expose to APM consumers |

**Cancellation and errors**

| Function | Notes |
|:--|:--|
| `Async.CancellationToken` | `Async<CancellationToken>` — read the ambient token inside a workflow |
| `Async.DefaultCancellationToken` / `Async.CancelDefaultToken()` | process-wide token used when none is supplied |
| `Async.OnCancel (interruption)` | register a compensation inside a workflow |
| `Async.TryCancelled (comp, handler)` | run `handler` if cancelled |
| `Async.Catch` | `Async<'T> -> Async<Choice<'T, exn>>` — note **`Choice`** |
| `Async.catch` `[Core 10]` | `Async<'T> -> Async<Result<'T, exn>>` — prefer this |
| `Async.catchWith` `[Core 10]` | `(exn -> 'T) -> Async<'T> -> Async<'T>` — replacement value, non-cancellation faults only |

**Thread control:** `Async.SwitchToNewThread`, `Async.SwitchToThreadPool`, `Async.SwitchToContext` (back to a UI `SynchronizationContext`).

## `Async`/`Task`/`ValueTask` transformation helpers

For short transformations where a full computation expression is noise. `M<'T>` stands for the respective type.

| Functions | Shape | Gate |
|:--|:--|:--|
| `Async.result`, `Task.result` | `'T -> M<'T>` | `[Core 10]` |
| `Async.map`, `Task.map` | `('T -> 'U) -> M<'T> -> M<'U>` | `[Core 10]` |
| `Async.bind`, `Task.bind` | `('T -> M<'U>) -> M<'T> -> M<'U>` | `[Core 10]` |
| `Async.ignore<'T>`, `Task.ignore<'T>` | `M<'T> -> M<unit>` — **explicit type argument required** | `[Core 10]` |
| `Async.catch`, `Task.catch` | `M<'T> -> M<Result<'T, exn>>` | `[Core 10]` |
| `Async.catchWith`, `Task.catchWith` | `(exn -> 'T) -> M<'T> -> M<'T>` | `[Core 10]` |
| `Async.empty`, `Task.empty` | `M<unit>` | `[Core 10]` |
| the same seven on `ValueTask` | — | `[Core 11]`, needs Core's `netstandard2.1`/`net10.0` build |
| `Task.ofValueTask` | `ValueTask<'T> -> Task<'T>` | `[Core 11]` |
| `ValueTask.ofTask` | `Task<'T> -> ValueTask<'T>` | `[Core 11]` |

**Verified:** on FSharp.Core 10.1 the `Async` and `Task` modules each expose exactly seven statics — `Bind, Catch, CatchWith, Ignore, Map, Result, get_Empty` — and `ValueTaskModule` does not exist. Microsoft's release notes group all of these under F# 11; the `Async`/`Task` halves in fact ship in the 10.x band.

```fsharp
open System.IO
open System.Threading

let fileLength (path: string) (ct: CancellationToken) =
    File.ReadAllTextAsync(path, ct)
    |> Task.map String.length
    |> Task.catch                      // Task<Result<int, exn>>
```

Cancellation is **not** converted into `Error` by `catch`, and `catchWith` does not run another async computation — it supplies a plain replacement value. `Task.empty` is `Task<unit>`, distinct from `Task.CompletedTask`.

## Bounded concurrency `[Core 11]`

| Function | Signature |
|:--|:--|
| `Task.parallelLimit` | `int -> CancellationToken -> seq<CancellationToken -> Task<'T>> -> Task<'T[]>` |
| `Task.parallelDoLimit` | `int -> CancellationToken -> seq<CancellationToken -> Task<unit>> -> Task<unit>` |
| `Task.sequential` | `CancellationToken -> seq<CancellationToken -> Task<'T>> -> Task<'T[]>` |
| `Task.sequentialDo` | `CancellationToken -> seq<CancellationToken -> Task<unit>> -> Task<unit>` |

```fsharp
let readFiles (paths: seq<string>) (ct: CancellationToken) =
    paths
    |> Seq.map (fun path -> fun token -> File.ReadAllTextAsync(path, token))
    |> Task.parallelLimit 4 ct         // at most 4 in flight, results in input order
```

Semantics to rely on: at most `limit` concurrent, **results in input order**; start and completion order unspecified. For `limit > 1` each factory gets a *linked* token that also fires on a sibling's failure. One failure propagates (unspecified which, if several). A concurrency limit is **not** a rate limit.

Pre-`[Core 11]` equivalent: `Async.Parallel(xs, maxDegreeOfParallelism = 4)` (F# 6+) or a `SemaphoreSlim` gate.

## `task { }` computation expression

```fsharp
open System.Threading.Tasks

let work () =
    task {
        let! a = fetchA ()
        and! b = fetchB ()             // [F# 10] concurrent await in task CE
        use client = new System.Net.Http.HttpClient()
        let! r = client.GetStringAsync "https://example.com"
        return combine a b r
    }
```

- `let! … and! …` awaits concurrently (`and!` in `task` is F# 10+; in `async` it has existed longer via applicative builders).
- `[F# 10]` type annotations on `let!`/`use!`/`and!` no longer need parentheses: `let! a: int = …`.
- `[F# 10]` `use! _ = …` discard pattern is allowed.
- `[F# 11]` `reraise ()` works in a `with` handler after an `await`.
- `[F# 9]` empty CE bodies are legal (`task { }`, `seq { }`) and call `Zero`.
- `task` is eager: building the CE value starts the work.

## `async { }` essentials

```fsharp
let fetchAll urls =
    async {
        let! ct = Async.CancellationToken          // ambient token, no plumbing
        let! results =
            urls
            |> Seq.map fetchOne
            |> Async.parallelLimit 8               // [Core 11]
        return Array.toList results
    }
```

- `do!` for `Async<unit>`, `let!` for a value, `return!` to tail-call another workflow, `use!` for `Async<#IDisposable>`.
- `try…with` / `try…finally` / `use` all work across suspension points.
- Recursion with `return!` is stack-safe; a loop built with `let!` + recursion is fine.
- Cancellation is cooperative and checked at every bind — long synchronous stretches never cancel.

## Interop bridges

```fsharp
// async -> task, carrying the caller's token
let asTask (ct: CancellationToken) (work: Async<'T>) : Task<'T> =
    work |> Task.startAsyncImmediate ct            // [Core 11]

// task -> async, keeping the workflow's token
async {
    let! text = Async.StartTaskImmediate(fun ct -> File.ReadAllTextAsync(path, ct))  // [Core 11]
    return text
}

// Pre-Core-11
async {
    let! ct = Async.CancellationToken
    return! File.ReadAllTextAsync(path, ct) |> Async.AwaitTask
}
```

## `MailboxProcessor<'Msg>` (actor)

```fsharp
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

agent.Post (Add 5)
let total = agent.PostAndReply Get                 // blocks
let total' = agent.PostAndAsyncReply Get           // Async<int>
```

API: `Start`/`StartImmediate`, `Post`, `TryPostAndReply`, `PostAndReply(?timeout)`, `PostAndAsyncReply`, `Receive(?timeout)`, `TryReceive`, `Scan`/`TryScan` (selective receive), `CurrentQueueLength`, `Error` event, `Dispose`.

Properties: single-threaded message processing, unbounded mailbox (back-pressure is **your** problem), and exceptions in the loop terminate the agent — subscribe to `Error`. For serious workloads prefer `System.Threading.Channels` with a `task` consumer.

## Pitfalls

- **`Async.Start` leaves failures unobservable — and on .NET Core that kills the process.** The exception is raised on a thread-pool thread with no handler, which is an *unhandled* exception. (Verified on .NET 8 / FSharp.Core 8: a failing `Async.Start` terminates the process; the old "exceptions are silently swallowed" folklore describes .NET Framework behaviour.) Use `Async.StartWithContinuations`, or `Async.StartAsTask` + `Async.Catch` and actually observe the task.
- **`Async.RunSynchronously` on a UI or request thread deadlocks** or starves the pool. It belongs in `main` and tests only.
- **A built `async` that is never started silently does nothing** — a `let _ = async { … }` is a no-op bug, unlike `task`.
- **`Async.AwaitTask` wraps exceptions** in `AggregateException`; your `with :? FileNotFoundException` handler won't fire. Use `Async.Await` `[Core 10]`, or match on `.InnerException`.
- **`Async.Parallel` over thousands of I/O workflows** exhausts connections — always bound with `maxDegreeOfParallelism`/`parallelLimit`.
- **`Task.parallelLimit` needs factories, not tasks.** `Seq.map (fun p -> File.ReadAllTextAsync p)` has already started everything; the factory must take the token: `fun p -> fun token -> File.ReadAllTextAsync(p, token)`.
- **`ValueTask` is single-consumption.** Never await it twice or pipe it through two transformations; `Task.ofValueTask` once, then reuse.
- **Cancellation tokens don't flow into `task { }` automatically.** Accept a `CancellationToken` parameter and pass it to every call; only `async` has an ambient token.
- **`Async.Catch` returns `Choice`, `Async.catch` returns `Result`.** The capitalization is the whole difference.
- **`Seq.map` + `Async.Parallel` is lazy** — the sequence is enumerated when `Parallel` runs, so side effects in the mapping are deferred.
- **`Task.ignore` requires the type argument**: `Task.ignore<int> t`, not `Task.ignore t`.
