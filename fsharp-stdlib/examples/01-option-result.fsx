// Option / Result: the whole decision space, runnable.
//   dotnet fsi 01-option-result.fsx

open System

// ---------- helpers FSharp.Core does not ship ----------

module Result =
    let ofOption error = function Some v -> Ok v | None -> Error error
    let iterError f = function Ok _ -> () | Error e -> f e
    let either onOk onError = function Ok v -> onOk v | Error e -> onError e
    /// Applicative apply, argument-ordered so the function-container pipes:
    ///   `Ok f |> Result.apply xResult`. Keeps the FIRST error.
    let apply x f =
        match f, x with
        | Ok g, Ok v -> Ok (g v)
        | Error e, Ok _ -> Error e
        | Ok _, Error e -> Error e
        | Error e, Error _ -> Error e

/// Minimal result builder — worth defining once you have 3+ dependent binds.
type ResultBuilder() =
    member _.Return v = Ok v
    member _.ReturnFrom (r: Result<_, _>) = r
    member _.Bind (r, f) = Result.bind f r
    member _.Zero () = Ok ()
    member _.Delay f = f
    member _.Run f = f ()

let result = ResultBuilder()

// ---------- domain ----------

type ConfigError =
    | Missing of key: string
    | NotAnInt of key: string * raw: string
    | OutOfRange of key: string * value: int * lo: int * hi: int

let describe = function
    | Missing k -> sprintf "%s is not set" k
    | NotAnInt (k, raw) -> sprintf "%s=%s is not an integer" k raw
    | OutOfRange (k, v, lo, hi) -> sprintf "%s=%d outside [%d..%d]" k v lo hi

// ---------- the null boundary: convert immediately ----------

let settings =
    dict [ "PORT", "8080"; "WORKERS", "abc"; "TIMEOUT", "99999" ]

/// IDictionary.TryGetValue via the tuple-return pattern -> option
let tryLookup key =
    match settings.TryGetValue key with
    | true, v -> Some v
    | false, _ -> None

/// Int32.TryParse as a reusable active pattern (invariant culture!)
let (|Int|_|) (s: string) =
    match Int32.TryParse(s, Globalization.NumberStyles.Integer, Globalization.CultureInfo.InvariantCulture) with
    | true, n -> Some n
    | _ -> None

// ---------- Option pipeline ----------

printfn "--- Option ---"

// defaultValue: DEFAULT first, option last (so it pipes)
let host = tryLookup "HOST" |> Option.defaultValue "localhost"
printfn "host            = %s" host

// defaultWith is lazy in the fallback
let expensiveDefault () = printfn "  (computing fallback)"; "generated"
printfn "present         = %s" (tryLookup "PORT" |> Option.defaultWith expensiveDefault)
printfn "absent          = %s" (tryLookup "NOPE" |> Option.defaultWith expensiveDefault)

// orElse: FALLBACK first, primary last — primary wins when Some
printfn "orElse          = %A" (tryLookup "PORT" |> Option.orElse (Some "fallback"))

// bind chains, filter guards, map transforms
let positivePort =
    tryLookup "PORT"
    |> Option.bind (fun raw -> match raw with Int n -> Some n | _ -> None)
    |> Option.filter (fun n -> n > 0)
printfn "positivePort    = %A" positivePort

// option collapses into collection pipelines — choose beats map+filter+get
let allInts =
    [ "PORT"; "WORKERS"; "TIMEOUT"; "NOPE" ]
    |> List.choose (fun k -> tryLookup k |> Option.bind (function Int n -> Some n | _ -> None))
printfn "allInts         = %A" allInts

// forall/exists on None differ — know which your guard wants
printfn "forall p None   = %b" (Option.forall (fun x -> x > 0) None)   // true
printfn "exists p None   = %b" (Option.exists (fun x -> x > 0) None)   // false

// effects use iter, not map
tryLookup "PORT" |> Option.iter (printfn "iter            = %s")

// .NET null / Nullable interop
printfn "ofObj null      = %A" (Option.ofObj (null: string))
printfn "ofNullable 5    = %A" (Option.ofNullable (Nullable 5))
printfn "toNullable      = %A" (Some 5 |> Option.toNullable)

// ---------- Result pipeline ----------

printfn "\n--- Result ---"

let readInt key =
    tryLookup key
    |> Result.ofOption (Missing key)
    |> Result.bind (fun raw ->
        match raw with
        | Int n -> Ok n
        | _ -> Error (NotAnInt (key, raw)))

let inRange lo hi key n =
    if n >= lo && n <= hi then Ok n else Error (OutOfRange (key, n, lo, hi))

let readBounded lo hi key =
    readInt key |> Result.bind (inRange lo hi key)

for key in [ "PORT"; "WORKERS"; "TIMEOUT"; "NOPE" ] do
    readBounded 1 65535 key
    |> Result.either
        (printfn "  %-8s ok    %d" key)
        (fun e -> printfn "  %-8s error %s" key (describe e))

// Dependent steps read better in a builder
type Config = { Port: int; Workers: int }

let loadConfig () =
    result {
        let! port = readBounded 1 65535 "PORT"
        let! workers = readBounded 1 256 "WORKERS"
        return { Port = port; Workers = workers }
    }

printfn "loadConfig      = %A" (loadConfig () |> Result.mapError describe)

// Independent validations: applicative keeps going, bind would stop at the first
let mkConfig p w = { Port = p; Workers = w }

let loadApplicative () =
    Ok mkConfig
    |> Result.apply (readBounded 1 65535 "PORT")
    |> Result.apply (readBounded 1 256 "WORKERS")

printfn "applicative     = %A" (loadApplicative () |> Result.mapError describe)

// mapError widens a narrow error at a module boundary
type AppError = ConfigFailed of string | Other of string
printfn "widened         = %A" (readInt "WORKERS" |> Result.mapError (describe >> ConfigFailed))

// toOption discards the reason — only where it truly does not matter
printfn "toOption        = %A" (readInt "WORKERS" |> Result.toOption)

// Result.defaultWith receives the error (unlike Option.defaultWith)
printfn "defaultWith     = %d" (readInt "WORKERS" |> Result.defaultWith (fun _ -> -1))

// ---------- ValueOption: same surface, struct representation ----------

// VERIFIED on FSharp.Core 10.1: the ValueOption module is real (28 statics) and the
// four option<->voption conversions exist. On FSharp.Core 8 the module exists too
// (26 statics) but those four conversions do NOT -- that is the only gap.
// Beware: the module compiles to `Microsoft.FSharp.Core.ValueOption`, NOT
// `ValueOptionModule`, so reflecting for the latter wrongly suggests it is absent.
printfn "\n--- ValueOption ---"

let vo = ValueSome 41 |> ValueOption.map ((+) 1)
printfn "voption         = %A" vo
printfn "defaultValue    = %d" (ValueNone |> ValueOption.defaultValue -1)
printfn "filter          = %A" (vo |> ValueOption.filter (fun x -> x > 100))
printfn "bind            = %A" (vo |> ValueOption.bind (fun x -> ValueSome (x * 2)))
// The [Core 10] conversions, both directions, on both modules:
printfn "VO.toOption     = %A" (ValueOption.toOption vo)
printfn "VO.ofOption     = %A" (ValueOption.ofOption (Some 1))
printfn "Opt.toValueOpt  = %A" (Option.toValueOption (Some 1))
printfn "Opt.ofValueOpt  = %A" (Option.ofValueOption vo)

// ---------- Choice, from older APIs ----------

printfn "\n--- Choice ---"
let ofChoice = function Choice1Of2 v -> Ok v | Choice2Of2 (e: exn) -> Error e.Message
let caught = Async.Catch (async { return 1 / 1 }) |> Async.RunSynchronously
printfn "Async.Catch     = %A" (ofChoice caught)
