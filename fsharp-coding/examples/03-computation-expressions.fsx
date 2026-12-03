/// Computation expressions: async, task, seq, result, option, and custom builders.
/// Demonstrates: async workflows, task expressions, lazy sequences, retry,
/// bounded parallelism, and writing your own builders.
///   dotnet fsi 03-computation-expressions.fsx

open System
open System.Threading.Tasks

// ===== ASYNC WORKFLOWS =====

let fetchUrl (url : string) : Async<string> =
    async {
        printfn "Fetching %s..." url
        do! Async.Sleep 100  // Simulated delay
        return sprintf "Content from %s" url
    }

/// Sequential: each request waits for the previous one.
/// A `for` loop in an async CE cannot rebind an immutable accumulator, so either
/// recurse or use a ResizeArray -- shown here because it is the honest minimum.
let fetchMultipleUrls (urls : string list) : Async<string list> =
    async {
        let acc = ResizeArray()
        for url in urls do
            let! content = fetchUrl url
            acc.Add content
        return List.ofSeq acc
    }

let fetchMultipleUrlsParallel (urls : string list) : Async<string list> =
    async {
        // Parallel: start all requests concurrently
        let! results =
            urls
            |> List.map fetchUrl
            |> Async.Parallel
        return List.ofArray results
    }

let fetchWithRetry (url : string) (maxRetries : int) : Async<string option> =
    let rec retry attempt =
        async {
            try
                let! result = fetchUrl url
                return Some result
            with
            | ex when attempt < maxRetries ->
                printfn "Attempt %d failed: %s. Retrying..." attempt ex.Message
                return! retry (attempt + 1)
            | ex ->
                printfn "Failed after %d attempts: %s" maxRetries ex.Message
                return None
        }
    retry 1

// ===== TASK EXPRESSIONS =====

let downloadAsync (url : string) : Task<string> =
    task {
        printfn "Downloading %s..." url
        do! Task.Delay 100
        return sprintf "Downloaded: %s" url
    }

let processMultiple (urls : string list) : Task<string list> =
    task {
        // Task.WhenAll for concurrent operations
        let downloadTasks = urls |> List.map downloadAsync
        let! results = Task.WhenAll downloadTasks
        return List.ofArray results
    }

/// GOTCHA: naming this parameter `task` shadows the `task` BUILDER, and the CE
/// then fails with "FS0708: ... builder defines a 'Return' method" -- a confusing
/// error whose real cause is the shadowing. Name it `work` instead.
/// Also note a real timeout needs Task.WhenAny; awaiting the task and catching
/// OperationCanceledException never fires, because nothing cancels it.
let withTimeout<'T> (timeoutMs : int) (work : Task<'T>) : Task<'T option> =
    task {
        let delay = Task.Delay timeoutMs
        let! winner = Task.WhenAny(work :> Task, delay)
        if System.Object.ReferenceEquals(winner, delay) then
            printfn "  Operation timed out after %dms" timeoutMs
            return None
        else
            let! value = work
            return Some value
    }

// ===== SEQ EXPRESSIONS =====

let lazyNumbers : seq<int> =
    seq {
        for i in 1..1000000 do
            yield i
    }

let lazyEvenNumbers : seq<int> =
    seq {
        for i in lazyNumbers do
            if i % 2 = 0 then
                yield i
    }

// Generator with yield! (composition)
let range start end_ =
    seq {
        for i in start..end_ do
            yield i
    }

let flatMap f xs =
    seq {
        for x in xs do
            yield! f x
    }

let neighbors x =
    seq {
        yield x - 1
        yield x
        yield x + 1
    }

let neighborPairs = lazyNumbers |> flatMap neighbors  // Lazy composition

// ===== RESULT EXPRESSION (custom) =====

type ResultBuilder () =
    member inline _.Bind(m : Result<'a, 'e>, f : 'a -> Result<'b, 'e>) : Result<'b, 'e> =
        Result.bind f m

    member inline _.Return(x : 'a) : Result<'a, 'e> =
        Ok x

    member inline _.ReturnFrom(m : Result<'a, 'e>) : Result<'a, 'e> =
        m

    member inline _.Zero() : Result<unit, 'e> =
        Ok ()

let result = ResultBuilder()

// Using result CE for error handling
let divide x y : Result<float, string> =
    result {
        if y = 0 then
            return! Error "Division by zero"
        else
            return float x / float y
    }

let calculate (x : int) (y : int) : Result<float, string> =
    result {
        let! sum = divide (x + y) 2
        let! product = divide (x * y) 3
        return sum + product
    }

// ===== OPTION COMPOSITION =====

/// There is no `Option.ofResult` in FSharp.Core, and TryParse returns a tuple
/// rather than a Result -- use the tuple-return pattern.
let tryParse (s : string) : Option<int> =
    match Int32.TryParse s with
    | true, v -> Some v
    | _ -> None

/// FSharp.Core ships no `option { }` builder either -- here is the minimum.
type OptionBuilder () =
    member _.Return v = Some v
    member _.ReturnFrom (o : _ option) = o
    member _.Bind (o, f) = Option.bind f o
    member _.Zero () = Some ()
    member _.Delay f = f
    member _.Run f = f ()

let option = OptionBuilder()

let optionChain : Option<int> =
    option {
        let! x = Some 10
        let! y = Some 20
        let! z = tryParse "12"
        return x + y + z
    }

let optionChainMissing : Option<int> =
    option {
        let! x = Some 10
        let! y = tryParse "not a number"   // None -> whole chain is None
        return x + y
    }

// ===== CUSTOM BUILDER: Maybe With Logging =====

type LoggingBuilder () =
    let log msg = printfn "[LOG] %s" msg

    member _.Bind(m : Option<'a>, f : 'a -> Option<'b>) : Option<'b> =
        log (sprintf "Binding: %A" m)
        Option.bind f m

    member _.Return(x : 'a) : Option<'a> =
        log (sprintf "Returning: %A" x)
        Some x

    member _.ReturnFrom(m : Option<'a>) : Option<'a> =
        log (sprintf "Returning from: %A" m)
        m

    member _.Delay(f : unit -> Option<'a>) : unit -> Option<'a> =
        f

    member _.Run(f : unit -> Option<'a>) : Option<'a> =
        log "Starting computation"
        let result = f ()
        log (sprintf "Completed: %A" result)
        result

let logging = LoggingBuilder()

let computeLogged : Option<int> =
    logging {
        let! x = Some 5
        let! y = Some 10
        let! z = Some 3
        return x + y + z
    }

// ===== ASYNC RESULT COMBINATION =====

let tryFetchUrl (url : string) : Async<Result<string, string>> =
    async {
        try
            let! content = fetchUrl url
            return Ok content
        with
        | ex -> return Error ex.Message
    }

let fetchAndParse (url : string) : Async<Result<int, string>> =
    async {
        let! fetchResult = tryFetchUrl url
        match fetchResult with
        | Ok content ->
            match Int32.TryParse content with
            | true, n -> return Ok n
            | false, _ -> return Error "Failed to parse as int"
        | Error err -> return Error err
    }

let fetchMultipleAndAggregate (urls : string list) : Async<Result<int, string>> =
    async {
        let! results =
            urls
            |> List.map fetchAndParse
            |> Async.Parallel

        let errors = results |> Array.choose (function Error e -> Some e | _ -> None)
        if errors.Length > 0 then
            return Error (String.concat "; " errors)
        else
            let values = results |> Array.choose (function Ok v -> Some v | _ -> None)
            return Ok (Array.sum values)
    }

// ===== DEMO =====

let demo () =
    printfn "=== async: sequential vs parallel ==="
    let sw = System.Diagnostics.Stopwatch.StartNew()
    let seqResults = fetchMultipleUrls [ "a"; "b"; "c" ] |> Async.RunSynchronously
    printfn "  sequential took %dms -> %A" sw.ElapsedMilliseconds seqResults
    sw.Restart()
    let parResults = fetchMultipleUrlsParallel [ "a"; "b"; "c" ] |> Async.RunSynchronously
    printfn "  parallel   took %dms -> %A" sw.ElapsedMilliseconds parResults

    printfn "\n=== async retry ==="
    match fetchWithRetry "http://example.com" 3 |> Async.RunSynchronously with
    | Some content -> printfn "  got: %s" content
    | None -> printfn "  gave up"

    printfn "\n=== task ==="
    printfn "  %s" (downloadAsync "http://example.com").Result
    printfn "  WhenAll -> %A" (processMultiple [ "x"; "y" ]).Result

    printfn "\n=== task timeout (Task.WhenAny) ==="
    // NB: `task { do! x; return y }` on ONE line with `;` does not parse --
    // the CE needs real line breaks (FS0748).
    let slow =
        task {
            do! Task.Delay 300
            return 42
        }
    printfn "  with 50ms budget  -> %A" (withTimeout 50 slow).Result
    let quick =
        task {
            do! Task.Delay 10
            return 42
        }
    printfn "  with 500ms budget -> %A" (withTimeout 500 quick).Result

    printfn "\n=== seq: lazy, nothing computed until taken ==="
    printfn "  first 5 of 1..1000000 : %A" (lazyNumbers |> Seq.take 5 |> Seq.toList)
    printfn "  first 5 evens         : %A" (lazyEvenNumbers |> Seq.take 5 |> Seq.toList)
    printfn "  flatMap neighbours    : %A" (neighborPairs |> Seq.take 6 |> Seq.toList)
    printfn "  range 3..6            : %A" (range 3 6 |> Seq.toList)

    printfn "\n=== result builder ==="
    printfn "  calculate 10 5 -> %A" (calculate 10 5)
    printfn "  divide by zero -> %A" (divide 1 0)
    printfn "  calculate 10 0 -> %A" (calculate 10 0)

    printfn "\n=== option builder ==="
    printfn "  all present -> %A" optionChain
    printfn "  one missing -> %A" optionChainMissing

    printfn "\n=== custom builder with logging (Delay/Run intercept the whole CE) ==="
    printfn "  final -> %A" computeLogged

    printfn "\n=== async + Result combined ==="
    printfn "  fetchAndParse        -> %A" (fetchAndParse "http://example.com" |> Async.RunSynchronously)
    printfn "  aggregate (2 urls)   -> %A"
        (fetchMultipleAndAggregate [ "a"; "b" ] |> Async.RunSynchronously)

demo ()
