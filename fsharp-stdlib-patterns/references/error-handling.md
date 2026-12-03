# Error handling patterns

## Choosing the mechanism

| Situation | Mechanism |
|:--|:--|
| Value may legitimately be absent, no reason needed | `option` |
| Operation may fail for reasons the caller branches on | `Result<'T, DU>` |
| Many independent validations, report them all | `Result<'T, 'Error list>` + applicative |
| Programmer error / broken invariant | exception (`invalidArg`, `invalidOp`, `failwith`) |
| Unrecoverable environment failure at the top level | let the exception propagate, log, exit |
| Cancellation | **never** convert to `Error` — let `OperationCanceledException` propagate |

The line: **expected failures are values; bugs are exceptions.** A function whose failure is in its specification returns `Result`.

## Designing the error type

```fsharp
// Good: closed, matchable, carries what the handler needs
type OrderError =
    | CartEmpty
    | ItemOutOfStock of sku: string * requested: int * available: int
    | PaymentDeclined of code: string
    | AddressInvalid of field: string

// Bad: callers can only log it
type OrderError = string
```

Keep per-module error DUs small and translate at boundaries with `Result.mapError`:

```fsharp
type AppError =
    | Order of OrderError
    | Storage of StorageError
    | Config of ConfigError

let placeOrder cart =
    validateCart cart |> Result.mapError Order
    |> Result.bind (fun c -> reserve c |> Result.mapError Storage)
```

This keeps the inner modules ignorant of the application's error vocabulary while giving the top level one exhaustive match.

## Pipelines without a builder

```fsharp
// Dependent steps: bind
let loadUser id =
    id
    |> fetchRow                       // Result<Row, DbError>
    |> Result.mapError Storage
    |> Result.bind parseRow           // Result<User, AppError>
    |> Result.map normalize

// Option: the same shape
config
|> Option.bind (fun c -> c.Database)
|> Option.bind (fun d -> d.Host)
|> Option.defaultValue "localhost"
```

`map` when the step cannot fail; `bind` when it can. A `map` returning `Result` is the tell-tale of a missing `bind` (you get `Result<Result<_,_>,_>`).

## The `result` builder

Worth defining once a function has three or more dependent binds.

```fsharp
type ResultBuilder() =
    member _.Return v = Ok v
    member _.ReturnFrom (r: Result<_,_>) = r
    member _.Bind (r, f) = Result.bind f r
    member _.Zero () = Ok ()
    member _.Delay f = f
    member _.Run f = f ()
    member _.Combine (a, b) = Result.bind (fun () -> b ()) a
    member _.TryWith (body, handler) = try body () with e -> handler e
    member _.TryFinally (body, compensation) = try body () finally compensation ()
    member _.Using (resource: #System.IDisposable, body) =
        try body resource finally if not (isNull (box resource)) then resource.Dispose()

let result = ResultBuilder()

// Now dependent steps read like straight-line code
let placeOrder cart address payment =
    result {
        let! validated = validateCart cart
        let! reserved = reserveStock validated
        let! shipping = quoteShipping reserved address
        let! charge = charge payment (total reserved + shipping)
        return { Items = reserved; Shipping = shipping; Charge = charge }
    }
```

An `option` builder is the same with `Option.bind`/`Some`. FSharp.Core ships **neither** — define them, or take FsToolkit.ErrorHandling, which also provides `taskResult`, `asyncResult`, and validation applicatives.

## Accumulating errors

`bind` short-circuits at the first failure — correct for *dependent* steps, wrong for *independent* validations where the user wants every problem at once.

```fsharp
// Applicative apply, argument-ordered so the function container pipes
module Result =
    let apply x f =
        match f, x with
        | Ok g, Ok v -> Ok (g v)
        | Error e1, Error e2 -> Error (e1 @ e2)      // requires 'Error = 'E list
        | Error e, Ok _ -> Error e
        | Ok _, Error e -> Error e

type Registration = { Name: string; Email: string; Age: int }

let validateName n = if n <> "" then Ok n else Error [ "name is required" ]
let validateEmail e = if e.Contains "@" then Ok e else Error [ "email is malformed" ]
let validateAge a = if a >= 18 && a < 130 then Ok a else Error [ "age out of range" ]

let register name email age =
    Ok (fun n e a -> { Name = n; Email = e; Age = a })
    |> Result.apply (validateName name)
    |> Result.apply (validateEmail email)
    |> Result.apply (validateAge age)

register "" "nope" 5
// Error ["name is required"; "email is malformed"; "age out of range"]
```

Note the error type must be a **monoid** (a list, or a type with a combine). The same shape with `bind` would report only `"name is required"`.

An alternative that avoids the applicative machinery — collect, then partition:

```fsharp
let validateAll (checks: Result<unit, string> list) =
    let errors = checks |> List.choose (function Error e -> Some e | Ok () -> None)
    if errors.IsEmpty then Ok () else Error errors
```

## Collections of Results

```fsharp
/// All must succeed (first error wins) — "traverse"
let sequence results =
    results
    |> List.fold (fun acc r ->
        match acc, r with
        | Ok xs, Ok x -> Ok (x :: xs)
        | Error e, _ -> Error e
        | _, Error e -> Error e) (Ok [])
    |> Result.map List.rev

/// Partition successes and failures — usually what batch processing wants
let partitionResults results =
    let oks = results |> List.choose (function Ok v -> Some v | _ -> None)
    let errs = results |> List.choose (function Error e -> Some e | _ -> None)
    oks, errs

// Processing a file where bad rows should be reported, not fatal
let processFile path =
    let oks, errs = File.ReadLines path |> Seq.map parseRow |> Seq.toList |> partitionResults
    printfn "%d rows ok, %d rejected" oks.Length errs.Length
    oks, errs
```

`sequence`/`traverse` when the batch is atomic; `partition` when partial success is acceptable. Deciding which is a product question, so make it explicit in the signature.

## The exception boundary

Wrap third-party and I/O code **once**, at the edge:

```fsharp
open System
open System.IO

type StorageError =
    | NotFound of path: string
    | Denied of path: string
    | IoFailure of message: string

let readFile path =
    try Ok (File.ReadAllText path)
    with
    | :? FileNotFoundException | :? DirectoryNotFoundException -> Error (NotFound path)
    | :? UnauthorizedAccessException -> Error (Denied path)
    | :? IOException as ex -> Error (IoFailure ex.Message)
    // Note: no catch-all. An unexpected exception IS a bug and should propagate.
```

Rules:
- **Catch specific exception types.** A bare `| ex ->` hides bugs and swallows `OutOfMemoryException`.
- **Never catch `OperationCanceledException`/`TaskCanceledException`** as a failure — rethrow, or let it through.
- **`reraise ()`** preserves the original stack trace; `raise ex` resets it. `reraise` only works inside a `with` block.
- `[F# 11]` `reraise ()` works after an `await` inside a computation expression.

```fsharp
// Log and rethrow without losing the throw site
try doWork () with
| ex ->
    logger.LogError(ex, "work failed")
    reraise ()
```

## Async and Result together

```fsharp
// The shape: Async<Result<'T,'E>>
let fetchAndParse url =
    async {
        match! tryFetch url with                      // Async<Result<string, FetchError>>
        | Error e -> return Error (Fetch e)
        | Ok body ->
            match parse body with
            | Error e -> return Error (Parse e)
            | Ok v -> return Ok v
    }

// An asyncResult builder removes the nesting (FsToolkit provides one)
let fetchAndParse' url =
    asyncResult {
        let! body = tryFetch url |> AsyncResult.mapError Fetch
        let! parsed = parse body |> Result.mapError Parse
        return parsed
    }

// Many in parallel, collecting failures rather than throwing
let fetchAll urls =
    async {
        let! results = urls |> Seq.map fetchAndParse |> fun xs -> Async.Parallel(xs, maxDegreeOfParallelism = 8)
        return results |> Array.toList |> partitionResults
    }
```

`[Core 10]` `Async.catch`/`Task.catch` turn an exception-throwing computation into `Async<Result<'T, exn>>` directly, which removes most hand-written `try/with` wrappers (verified present on FSharp.Core 10.1):

```fsharp
let safe = work |> Async.catch         // Async<Result<'T, exn>>
```

Remember that the capitalized `Async.Catch` returns `Choice`, not `Result` — and on FSharp.Core 8 the lowercase one does not exist at all.

## Validation at the type level

The strongest error handling is the error that cannot occur.

```fsharp
// Instead of validating everywhere, construct once and carry proof in the type
type Email = private Email of string

module Email =
    let create (s: string) =
        if s.Contains "@" && s.Length <= 254 then Ok (Email s)
        else Error (sprintf "invalid email: %s" s)
    let value (Email s) = s

// Downstream functions take Email and cannot be given garbage
let send (to': Email) subject body = ...
```

Private constructor + smart constructor (`create`) + accessor is the F# idiom for a *validated* value. Put it in its own module so `private` actually hides the constructor. Combine with a signature file (`.fsi`) when the boundary must be enforced across assemblies.

## Anti-patterns

```fsharp
// Exceptions as control flow for an expected case
try Some (Map.find key m) with :? KeyNotFoundException -> None   // use Map.tryFind

// Option.get / .Value — an unchecked assertion
let v = (Map.tryFind key m).Value

// Stringly-typed errors that callers must parse
Error (sprintf "failed: %s at %d" reason line)

// A catch-all that hides bugs
try work () with _ -> None

// Swallowing cancellation
try work () with ex -> Error ex.Message        // also catches cancellation

// bool success flags with out-params, C#-style
let tryThing (x: int) (result: byref<string>) : bool = ...

// Result<'T, exn> as a habit — it is barely better than an exception,
// because callers still cannot branch without type tests
```
