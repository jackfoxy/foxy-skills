/// Pattern matching and active patterns: advanced decomposition
/// Demonstrates: exhaustive matching, guards, active patterns, nested patterns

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
            let itemStrings = items |> List.map (jsonToPrettyString (indent + 2))
            let content = String.concat (",\n" + String.replicate indent " ") itemStrings
            sprintf "[\n%s%s\n%s]" (String.replicate (indent + 2) " ") content (String.replicate indent " ")
    | Object pairs ->
        match pairs with
        | [] -> "{}"
        | _ ->
            let pairStrings =
                pairs
                |> List.map (fun (k, v) -> sprintf "\"%s\": %s" k (jsonToPrettyString (indent + 2) v))
            let content = String.concat (",\n" + String.replicate indent " ") pairStrings
            sprintf "{\n%s%s\n%s}" (String.replicate (indent + 2) " ") content (String.replicate indent " ")

// Active patterns in list processing
let classifyNumbers (numbers : int list) : (string * int list) list =
    let classify = function
        | DivisibleBy 15 (q) -> "FizzBuzz", q
        | DivisibleBy 3 (q) -> "Fizz", q
        | DivisibleBy 5 (q) -> "Buzz", q
        | Even -> "Even", 0
        | Odd -> "Odd", 0

    numbers
    |> List.map (fun n -> classify n)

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

// Record patterns with field extraction
let extractUserData record =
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

    // Status code handling
    let responses = [200; 404; 500; 503]
    responses
    |> List.iter (fun code ->
        match code with
        | Success _ -> printfn "HTTP %d: Success" code
        | ClientError _ -> printfn "HTTP %d: Client Error" code
        | ServerError _ -> printfn "HTTP %d: Server Error" code
        | Other _ -> printfn "HTTP %d: Other" code)
