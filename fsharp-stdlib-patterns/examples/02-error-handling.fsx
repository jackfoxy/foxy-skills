// Error handling: Result pipelines, a result builder, applicative accumulation,
// collections of Results, the exception boundary, and validated types.
//   dotnet fsi 02-error-handling.fsx

open System

// ============ the helpers FSharp.Core does not ship ============

module Result =
    let ofOption error = function Some v -> Ok v | None -> Error error
    let iterError f = function Ok _ -> () | Error e -> f e
    let either onOk onError = function Ok v -> onOk v | Error e -> onError e
    /// Applicative apply for a LIST error type: accumulates both sides.
    let applyA x f =
        match f, x with
        | Ok g, Ok v -> Ok (g v)
        | Error e1, Error e2 -> Error (e1 @ e2)
        | Error e, Ok _ -> Error e
        | Ok _, Error e -> Error e
    /// All-or-nothing over a list (traverse); first error wins.
    let sequence results =
        results
        |> List.fold (fun acc r ->
            match acc, r with
            | Ok xs, Ok x -> Ok (x :: xs)
            | Error e, _ -> Error e
            | _, Error e -> Error e) (Ok [])
        |> Result.map List.rev
    /// Partial success: split successes from failures.
    let partition results =
        results |> List.choose (function Ok v -> Some v | _ -> None),
        results |> List.choose (function Error e -> Some e | _ -> None)

type ResultBuilder() =
    member _.Return v = Ok v
    member _.ReturnFrom (r: Result<_, _>) = r
    member _.Bind (r, f) = Result.bind f r
    member _.Zero () = Ok ()
    member _.Delay f = f
    member _.Run f = f ()

let result = ResultBuilder()

type OptionBuilder() =
    member _.Return v = Some v
    member _.ReturnFrom (o: _ option) = o
    member _.Bind (o, f) = Option.bind f o
    member _.Zero () = Some ()
    member _.Delay f = f
    member _.Run f = f ()

let option = OptionBuilder()

// ============ 1. designing the error type ============

printfn "--- typed errors let callers BRANCH, strings only let them log ---"

type ValidationError =
    | Required of field: string
    | TooLong of field: string * max: int * actual: int
    | Malformed of field: string * value: string
    | OutOfRange of field: string * value: int * lo: int * hi: int

let render = function
    | Required f -> sprintf "%s is required" f
    | TooLong (f, m, a) -> sprintf "%s is %d chars, max %d" f a m
    | Malformed (f, v) -> sprintf "%s is malformed: %s" f v
    | OutOfRange (f, v, lo, hi) -> sprintf "%s=%d outside [%d..%d]" f v lo hi

// A caller can react differently per case — impossible with a string error
let isUserFixable = function
    | Required _ | Malformed _ | OutOfRange _ -> true
    | TooLong _ -> true
printfn "  branchable: %b" (isUserFixable (Required "name"))

// ============ 2. bind: dependent steps, short-circuit ============

printfn "\n--- bind short-circuits (correct for DEPENDENT steps) ---"

type Registration = { Name: string; Email: string; Age: int }

let checkRequired field value =
    if String.IsNullOrWhiteSpace value then Error [ Required field ] else Ok value

let checkLength field maxLen (value: string) =
    if value.Length > maxLen then Error [ TooLong (field, maxLen, value.Length) ] else Ok value

let checkEmail (value: string) =
    if value.Contains "@" && value.Contains "." then Ok value
    else Error [ Malformed ("email", value) ]

let checkAge value =
    if value >= 18 && value < 130 then Ok value
    else Error [ OutOfRange ("age", value, 18, 129) ]

// Dependent: no point checking length of a value that is missing
let validateName name =
    name |> checkRequired "name" |> Result.bind (checkLength "name" 20)

printfn "  valid name     : %A" (validateName "ada" |> Result.mapError (List.map render))
printfn "  empty name     : %A" (validateName "" |> Result.mapError (List.map render))
printfn "  long name      : %A" (validateName (String.replicate 30 "x") |> Result.mapError (List.map render))

printfn "\n--- the result builder, for 3+ dependent binds ---"
let buildRegistration name email age =
    result {
        let! name = validateName name
        let! email = checkRequired "email" email |> Result.bind checkEmail
        let! age = checkAge age
        return { Name = name; Email = email; Age = age }
    }
printfn "  all good       : %A" (buildRegistration "ada" "a@b.com" 30 |> Result.mapError (List.map render))
printfn "  first failure  : %A" (buildRegistration "" "nope" 5 |> Result.mapError (List.map render))
printfn "                   ^ only ONE error: bind stopped at the first"

// ============ 3. applicative: independent validations, ALL errors ============

printfn "\n--- applicative collects EVERY error (correct for INDEPENDENT fields) ---"
let registerAll name email age =
    Ok (fun n e a -> { Name = n; Email = e; Age = a })
    |> Result.applyA (validateName name)
    |> Result.applyA (checkRequired "email" email |> Result.bind checkEmail)
    |> Result.applyA (checkAge age)

printfn "  all good       : %A" (registerAll "ada" "a@b.com" 30 |> Result.mapError (List.map render))
match registerAll "" "nope" 5 with
| Ok r -> printfn "  %A" r
| Error errs ->
    printfn "  %d errors reported at once:" errs.Length
    for e in errs do printfn "    - %s" (render e)

// A simpler alternative when you only need unit checks
printfn "\n--- collect-then-partition, no applicative machinery ---"
let validateAll checks =
    let errors = checks |> List.choose (function Error e -> Some e | Ok () -> None)
    if errors.IsEmpty then Ok () else Error (List.concat errors)

let checks =
    [ checkRequired "name" "" |> Result.map ignore
      checkEmail "nope" |> Result.map ignore
      checkAge 5 |> Result.map ignore ]
printfn "  %A" (validateAll checks |> Result.mapError (List.map render))

// ============ 4. collections of Results ============

printfn "\n--- atomic (sequence) vs partial-success (partition) ---"
let rows = [ Ok 1; Error [ Required "x" ]; Ok 3; Error [ Malformed ("y", "?") ] ]
printfn "  sequence (atomic)  : %A" (Result.sequence rows |> Result.mapError (List.map render))
let oks, errs = Result.partition rows
printfn "  partition: %d ok, %d rejected" oks.Length errs.Length
printfn "    ok       : %A" oks
printfn "    rejected : %A" (errs |> List.concat |> List.map render)
printfn "  (sequence when the batch is atomic; partition when partial success is OK)"

// ============ 5. the exception boundary ============

printfn "\n--- wrap exceptions ONCE, at the edge, with SPECIFIC types ---"

type StorageError =
    | NotFound of path: string
    | Denied of path: string
    | IoFailure of message: string

let readFile path =
    try Ok (IO.File.ReadAllText path)
    with
    | :? IO.FileNotFoundException | :? IO.DirectoryNotFoundException -> Error (NotFound path)
    | :? UnauthorizedAccessException -> Error (Denied path)
    | :? IO.IOException as ex -> Error (IoFailure ex.Message)
    // Deliberately NO catch-all: an unexpected exception is a bug and must propagate.

printfn "  missing file   : %A" (readFile "/definitely/not/here.txt")
let self = IO.Path.Combine(__SOURCE_DIRECTORY__, __SOURCE_FILE__)
printfn "  this script    : %A" (readFile self |> Result.map (fun s -> sprintf "%d chars" s.Length))

printfn "\n--- reraise preserves the throw site; raise resets it ---"
let logAndRethrow () =
    try failwith "inner failure"
    with ex ->
        printfn "    logged: %s" ex.Message
        reraise ()
try logAndRethrow () with ex -> printfn "  caught again: %s" ex.Message

printfn "\n--- NEVER swallow cancellation ---"
let badCatch work = try Ok (work ()) with ex -> Error ex.Message     // also eats cancellation
let goodCatch work =
    try Ok (work ())
    with
    | :? OperationCanceledException -> reraise ()
    | ex -> Error ex.Message
printfn "  goodCatch on failure : %A" (goodCatch (fun () -> failwith "boom"))
try goodCatch (fun () -> raise (OperationCanceledException())) |> ignore
with :? OperationCanceledException -> printfn "  cancellation propagated, not converted to Error"

// ============ 6. validated types: make the error impossible ============

printfn "\n--- smart constructor: validate once, carry proof in the type ---"

module Email =
    type T = private Email of string
    let create (s: string) =
        if String.IsNullOrWhiteSpace s then Error (Required "email")
        elif not (s.Contains "@" && s.Contains ".") then Error (Malformed ("email", s))
        elif s.Length > 254 then Error (TooLong ("email", 254, s.Length))
        else Ok (Email (s.Trim().ToLowerInvariant()))
    let value (Email s) = s

// Downstream functions take Email.T and CANNOT be handed garbage —
// no defensive validation, no possible failure.
let sendWelcome (to': Email.T) = sprintf "welcome mail queued for %s" (Email.value to')

printfn "  good           : %A" (Email.create "  ADA@Example.COM " |> Result.map sendWelcome)
printfn "  bad            : %A" (Email.create "nope" |> Result.mapError render)
// Email.T cannot be constructed directly: `Email.Email "x"` is inaccessible.

// ============ 7. option builder and chaining ============

printfn "\n--- option: the same shapes, no reason attached ---"
let settings = dict [ "host", "localhost"; "port", "8080" ]
let tryGet k = match settings.TryGetValue k with true, v -> Some v | _ -> None
let tryInt (s: string) = match Int32.TryParse s with true, v -> Some v | _ -> None

let endpoint =
    option {
        let! host = tryGet "host"
        let! portRaw = tryGet "port"
        let! port = tryInt portRaw
        return sprintf "%s:%d" host port
    }
printfn "  endpoint       : %A" endpoint

let missing =
    option {
        let! host = tryGet "host"
        let! scheme = tryGet "scheme"          // absent -> whole thing is None
        return sprintf "%s://%s" scheme host
    }
printfn "  missing key    : %A" missing

// Option -> Result when you need to explain the absence
printfn "  as Result      : %A"
    (tryGet "scheme" |> Result.ofOption (Required "scheme") |> Result.mapError render)

// ============ 8. anti-patterns, side by side ============

printfn "\n--- anti-patterns vs fixes ---"
let m = Map.ofList [ (1, "a") ]

// exceptions as control flow for an expected case
let bad1 () = try Some (Map.find 2 m) with :? Collections.Generic.KeyNotFoundException -> None
let good1 () = Map.tryFind 2 m
printfn "  exception-as-flow : %A  ->  Map.tryFind: %A" (bad1 ()) (good1 ())

// Option.get is an unchecked assertion
printfn "  Option.get on None would throw; defaultValue: %s"
    (Map.tryFind 2 m |> Option.defaultValue "<none>")

// catch-all hides bugs
let bad3 () = try Ok (1 / 0) with _ -> Error "something went wrong"
printfn "  catch-all         : %A  <- which failure? unknowable" (bad3 ())
let good3 () = try Ok (1 / 0) with :? DivideByZeroException -> Error (Malformed ("divisor", "0"))
printfn "  specific          : %A" (good3 () |> Result.mapError render)
