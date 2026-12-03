/// Computation expressions: async, task, seq, result, and custom builders
/// Demonstrates: async workflows, task expressions, lazy evaluation, monadic composition

open System
open System.Threading.Tasks

// ===== ASYNC WORKFLOWS =====

let fetchUrl (url : string) : Async<string> =
    async {
        printfn "Fetching %s..." url
        do! Async.Sleep 100  // Simulated delay
        return sprintf "Content from %s" url
    }

let fetchMultipleUrls (urls : string list) : Async<string list> =
    async {
        // Sequential: wait for each request before starting the next
        let results = []
        for url in urls do
            let! content = fetchUrl url
            results |> ignore  // In real code, collect results
        return []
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

let withTimeout<'T> (timeoutMs : int) (task : Task<'T>) : Task<'T option> =
    task {
        try
            use cts = new System.Threading.CancellationTokenSource(timeoutMs)
            let! result = task
            return Some result
        with
        | :? OperationCanceledException ->
            printfn "Operation timed out after %dms" timeoutMs
            return None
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

let tryParse (s : string) : Option<int> =
    Option.ofResult (Int32.TryParse s)

let optionChain : Option<int> =
    option {
        let! x = Some 10
        let! y = Some 20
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
    // Async retry
    printfn "=== Async Retry ==="
    let asyncRetry = fetchWithRetry "http://example.com" 3
    // Async.RunSynchronously asyncRetry |> ignore

    // Task
    printfn "\n=== Task ==="
    let taskDemo = downloadAsync "http://example.com"
    // taskDemo.Wait()

    // Seq
    printfn "\n=== Seq (lazy) ==="
    lazyNumbers
    |> Seq.take 5
    |> Seq.iter (printfn "Number: %d")

    // Result
    printfn "\n=== Result ==="
    match calculate 10 5 with
    | Ok value -> printfn "Result: %f" value
    | Error err -> printfn "Error: %s" err

    // Custom builder
    printfn "\n=== Custom Logging Builder ==="
    match computeLogged with
    | Some value -> printfn "Final: %d" value
    | None -> printfn "Failed"
