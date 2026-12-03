/// Pattern matching and active patterns: advanced decomposition.
/// Demonstrates: exhaustive matching, guards, single-case/multi-case/parameterized
/// active patterns, nested patterns, record patterns, or-patterns.
///   dotnet fsi 02-pattern-matching.fsx

// Single-case active pattern: parser
let (|ParseInt|_|) (s : string) : int option =
    match System.Int32.TryParse s with
    | true, n -> Some n
    | _ -> None

// Partial active pattern: classification
let (|Even|Odd|) n =
    if n % 2 = 0 then Even else Odd

// Parameterized active pattern: divisibility test
let (|DivisibleBy|_|) divisor n =
    if n % divisor = 0 then Some (n / divisor) else None

// Multi-case active pattern: HTTP status code classification
let (|Success|ClientError|ServerError|Other|) (statusCode : int) =
    match statusCode with
    | code when code >= 200 && code < 300 -> Success code
    | code when code >= 400 && code < 500 -> ClientError code
    | code when code >= 500 && code < 600 -> ServerError code
    | code -> Other code

type Request = {
    Method : string
    Path : string
    Headers : (string * string) list
}

type Response = {
    StatusCode : int
    Body : string
    Headers : (string * string) list
}

// Pattern matching on tuples with guards
let handleResponse (request : Request) (response : Response) : string =
    match request.Method, response.StatusCode with
    | "GET", Success code -> sprintf "Successfully retrieved (HTTP %d)" code
    | "POST", Success 201 -> sprintf "Resource created"
    | "POST", Success _ -> sprintf "POST succeeded"
    | "DELETE", Success 204 -> sprintf "Resource deleted"

    | ("GET" | "DELETE"), ClientError 404 -> "Resource not found"
    | _, ClientError code -> sprintf "Client error (HTTP %d)" code

    | _, ServerError 500 -> "Internal server error"
    | _, ServerError 503 -> "Service unavailable"
    | _, ServerError code -> sprintf "Server error (HTTP %d)" code

    | _, Other code -> sprintf "Unexpected status code: %d" code

    // Required: `request.Method` is a string, so the tuple can never be proven
    // exhaustive no matter how many status cases are covered. Without this the
    // compiler emits FS0025. A DU for the method would remove the need.
    | method_, code -> sprintf "Unhandled: %s with HTTP %d" method_ code

// Nested pattern matching
type JsonValue =
    | Null
    | Bool of bool
    | Number of float
    | String of string
    | Array of JsonValue list
    | Object of (string * JsonValue) list

let rec jsonToPrettyString indent (value : JsonValue) : string =
    match value with
    | Null -> "null"
    | Bool b -> if b then "true" else "false"
    | Number n -> n.ToString()
    | String s -> sprintf "\"%s\"" s
    | Array items ->
        match items with
        | [] -> "[]"
        | _ ->
            let pad = String.replicate (indent + 2) " "
            let itemStrings = items |> List.map (jsonToPrettyString (indent + 2))
            let content = String.concat (",\n" + pad) itemStrings
            sprintf "[\n%s%s\n%s]" pad content (String.replicate indent " ")
    | Object pairs ->
        match pairs with
        | [] -> "{}"
        | _ ->
            let pad = String.replicate (indent + 2) " "
            let pairStrings =
                pairs
                |> List.map (fun (k, v) -> sprintf "\"%s\": %s" k (jsonToPrettyString (indent + 2) v))
            let content = String.concat (",\n" + pad) pairStrings
            sprintf "{\n%s%s\n%s}" pad content (String.replicate indent " ")

// Active patterns in list processing.
// Note the ORDER: DivisibleBy 15 must precede 3 and 5, exactly as in FizzBuzz.
// The second element is the quotient from the parameterized pattern, or 0 when
// only the Even/Odd classification applied.
let classifyNumbers (numbers : int list) : (string * int) list =
    let classify n =
        match n with
        | DivisibleBy 15 q -> "FizzBuzz", q
        | DivisibleBy 3 q -> "Fizz", q
        | DivisibleBy 5 q -> "Buzz", q
        | Even -> "Even", 0
        | Odd -> "Odd", 0

    numbers |> List.map classify

// Pattern matching with guards and active patterns
let parseAndClassify (inputs : string list) : (int * string) list =
    inputs
    |> List.choose (fun input ->
        match input with
        | ParseInt n ->
            match n with
            | Even -> Some (n, "even")
            | Odd -> Some (n, "odd")
        | _ -> None)

// Record patterns with field extraction. The annotation is required -- a record
// pattern does not by itself tell inference which record type is meant.
let extractUserData (record : Request) =
    match record with
    | { Method = "POST"; Path = path; Headers = headers } ->
        let contentType =
            headers
            |> List.tryFind (fun (k, _) -> k.ToLower() = "content-type")
            |> Option.map snd
        sprintf "POST to %s with content-type: %A" path contentType

    | { Method = method_; Path = path } ->
        sprintf "%s %s" method_ path

// Or-patterns to combine similar cases
let isIdempotentMethod method_ =
    match method_ with
    | "GET" | "HEAD" | "OPTIONS" | "TRACE" | "PUT" | "DELETE" -> true
    | _ -> false

// Combining multiple pattern types
let processRequest (request : Request) : string =
    match request with
    | { Method = m; Path = p } when List.length request.Headers > 0 ->
        let headerCount = request.Headers.Length
        sprintf "Processing %s %s with %d header(s)" m p headerCount

    | { Method = ("GET" | "HEAD"); Path = "/" } ->
        "Serving homepage"

    | { Method = "POST"; Path = path; Headers = headers } when
        headers
        |> List.exists (fun (k, v) -> k.ToLower() = "authorization" && v <> "")
        ->
        sprintf "Authenticated POST to %s" path

    | request ->
        sprintf "Request to %s" request.Path

// Demo
let demo () =
    // Active patterns in action
    let numbers = [1; 2; 3; 4; 5; 15; 30]
    let classified = classifyNumbers numbers
    printfn "Classification: %A" classified

    // Parse and classify
    let inputs = ["42"; "not a number"; "13"; "twenty"]
    let parsed = parseAndClassify inputs
    printfn "Parsed: %A" parsed

    // JSON pretty printing
    let json =
        Object [
            "name", String "John"
            "age", Number 30.0
            "active", Bool true
            "tags", Array [String "admin"; String "user"]
        ]
    printfn "JSON:\n%s" (jsonToPrettyString 0 json)

    // Status code handling via the multi-case active pattern
    printfn "\nStatus classification:"
    [200; 404; 500; 503; 302]
    |> List.iter (fun code ->
        match code with
        | Success _ -> printfn "  HTTP %d: Success" code
        | ClientError _ -> printfn "  HTTP %d: Client Error" code
        | ServerError _ -> printfn "  HTTP %d: Server Error" code
        | Other _ -> printfn "  HTTP %d: Other" code)

    // Tuple matching with guards and or-patterns
    printfn "\nResponse handling:"
    let mkReq m p = { Method = m; Path = p; Headers = [] }
    let mkRes c = { StatusCode = c; Body = ""; Headers = [] }
    for m, c in [ "GET", 200; "POST", 201; "DELETE", 204; "GET", 404
                  "PUT", 403; "GET", 500; "GET", 503; "PATCH", 302 ] do
        printfn "  %-6s %d -> %s" m c (handleResponse (mkReq m "/x") (mkRes c))

    // Record patterns
    printfn "\nRecord patterns:"
    // The inner parens make the single-element list of tuples explicit (FS3886)
    let posted =
        { Method = "POST"; Path = "/api"; Headers = [ ("Content-Type", "application/json") ] }
    printfn "  %s" (extractUserData posted)
    printfn "  %s" (extractUserData (mkReq "GET" "/home"))
    printfn "  processRequest (headers)   : %s" (processRequest posted)
    printfn "  processRequest (homepage)  : %s" (processRequest (mkReq "GET" "/"))
    printfn "  processRequest (plain)     : %s" (processRequest (mkReq "PATCH" "/thing"))

    // Or-patterns
    let idempotence =
        [ "GET"; "POST"; "PUT"; "PATCH" ] |> List.map (fun m -> m, isIdempotentMethod m)
    printfn "\nIdempotent methods: %A" idempotence

demo ()
