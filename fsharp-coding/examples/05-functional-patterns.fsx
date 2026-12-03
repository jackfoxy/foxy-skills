/// Functional patterns: pipelines, composition, immutability, folds,
/// validation, laziness, railway-oriented programming, applicatives, CPS.
///   dotnet fsi 05-functional-patterns.fsx

open System

// FSharp.Core ships no `result { }` builder -- define the minimum we need.
type ResultBuilder() =
    member _.Return v = Ok v
    member _.ReturnFrom (r: Result<_, _>) = r
    member _.Bind (r, f) = Result.bind f r
    member _.Zero () = Ok ()
    member _.Delay f = f
    member _.Run f = f ()

let result = ResultBuilder()

// ===== BASIC PIPELINES =====

printfn "=== pipelines ==="

let pipelineBasic =
    [ 1..5 ]
    |> List.filter (fun x -> x % 2 = 1)   // odds:    [1; 3; 5]
    |> List.map (fun x -> x * x)          // squares: [1; 9; 25]
    |> List.sum                           // 35
printfn "  filter |> map |> sum = %d" pipelineBasic

// ===== COMPOSITION =====

// NOTE: `>>` and `<<` are already in FSharp.Core. An earlier draft of this file
// redefined them -- don't. Shadowing a prelude operator breaks every later use
// and the resulting error lands nowhere near the cause.

let isOdd x = x % 2 <> 0
let square x = x * x
let double x = x * 2

// Composition must type-check end to end: `isOdd >> square` is a type error
// because isOdd returns bool and square wants a number. Compose the arithmetic,
// and keep the predicate as a predicate.
let squareThenDouble = square >> double

printfn "  square >> double of 1..5   = %A" ([ 1..5 ] |> List.map squareThenDouble)
printfn "  predicate stays a filter   = %A" ([ 1..5 ] |> List.filter isOdd |> List.map squareThenDouble)

// ===== PARTIAL APPLICATION =====

printfn "\n=== partial application ==="

let add x y = x + y
let addFive = add 5
printfn "  addFive over [1;2;3]       = %A" ([ 1; 2; 3 ] |> List.map addFive)

// Configuration first, subject last -- that is what makes a function pipeable.
let replace (target: string) (replacement: string) (s: string) = s.Replace(target, replacement)
let underscoreSpaces = replace " " "_"
let underscoreHyphens = replace "-" "_"

let filenames = [ "my file.txt"; "my-document.pdf"; "another file.doc" ]
printfn "  normalized filenames       = %A"
    (filenames |> List.map (underscoreSpaces >> underscoreHyphens))

// ===== IMMUTABILITY =====

printfn "\n=== immutability and non-destructive update ==="

type Point = { X: float; Y: float }

let p1 = { X = 1.0; Y = 2.0 }
let p2 = { p1 with X = 5.0 }              // new value, Y preserved
let p3 = { p1 with X = 3.0; Y = 4.0 }
printfn "  p1 %A unchanged by p2 %A" p1 p2
printfn "  p3                         = %A" p3

let numbers = [ 1; 2; 3 ]
printfn "  numbers @ [4;5]            = %A (original still %A)" (numbers @ [ 4; 5 ]) numbers
printfn "  0 :: numbers               = %A" (0 :: numbers)
match numbers with
| head :: tail -> printfn "  destructured               = head %d, tail %A" head tail
| [] -> ()

// ===== FOLD FAMILY =====

printfn "\n=== fold / foldBack / scan / mapFold / unfold ==="

let sumWithFold xs = List.fold (fun acc x -> acc + x) 0 xs
let productWithFold xs = List.fold (fun acc x -> acc * x) 1 xs
let reverseWithFold xs = List.fold (fun acc x -> x :: acc) [] xs

printfn "  fold sum                   = %d" (sumWithFold [ 1..5 ])
printfn "  fold product               = %d" (productWithFold [ 1..5 ])
printfn "  fold reverse               = %A" (reverseWithFold [ 1..5 ])
printfn "  foldBack (right-assoc)     = %s" (List.foldBack (fun x acc -> string x + acc) [ 1..5 ] "|")
printfn "  scan (running totals)      = %A" (List.scan (+) 0 [ 1..5 ])
printfn "  mapFold (transform+state)  = %A" (List.mapFold (fun i x -> (i, x), i + 1) 1 [ "a"; "b"; "c" ])
printfn "  unfold (generate)          = %A"
    (List.unfold (fun x -> if x > 50 then None else Some (x, x * 2)) 1)

/// Building a histogram by folding into a Map
type Histogram = Map<int, int>

let buildHistogram (xs: int list) : Histogram =
    xs
    |> List.fold (fun histogram x ->
        histogram |> Map.change x (function Some n -> Some (n + 1) | None -> Some 1)) Map.empty

printfn "  histogram                  = %A" (buildHistogram [ 1; 2; 2; 3; 3; 3 ] |> Map.toList)

// ===== VALIDATION WITH Result =====

printfn "\n=== validation: bind short-circuits ==="

type Validation<'T> = Result<'T, string list>

let validateName (name: string) : Validation<string> =
    if String.IsNullOrWhiteSpace name then Error [ "name is required" ] else Ok name

let validateAge age : Validation<int> =
    if age < 0 || age > 150 then Error [ "age must be between 0 and 150" ] else Ok age

let validateEmail (email: string) : Validation<string> =
    if email.Contains "@" && email.Contains "." then Ok email
    else Error [ "invalid email format" ]

let validatePassword (password: string) : Validation<string> =
    if password.Length < 8 then Error [ "password must be at least 8 characters" ]
    elif not (password |> Seq.exists Char.IsUpper) then Error [ "password needs an uppercase letter" ]
    else Ok password

/// bind-based: stops at the FIRST failure
let validateUser name age email password : Validation<string> =
    result {
        let! name = validateName name
        let! age = validateAge age
        let! email = validateEmail email
        let! _ = validatePassword password
        return sprintf "%s <%s>, age %d" name email age
    }

printfn "  all valid                  = %A" (validateUser "Alice" 30 "a@b.com" "SecurePass1")
printfn "  several bad, one reported  = %A" (validateUser "" -5 "nope" "short")

// ===== APPLICATIVE: collect EVERY error =====

printfn "\n=== validation: applicative accumulates ==="

/// Argument-ordered so the function container pipes.
let applyV x f =
    match f, x with
    | Ok g, Ok v -> Ok (g v)
    | Error e1, Error e2 -> Error (e1 @ e2)
    | Error e, Ok _ -> Error e
    | Ok _, Error e -> Error e

let createUser name age email password =
    Ok (fun n a e _ -> sprintf "%s <%s>, age %d" n e a)
    |> applyV (validateName name)
    |> applyV (validateAge age)
    |> applyV (validateEmail email)
    |> applyV (validatePassword password)

printfn "  all valid                  = %A" (createUser "Alice" 30 "a@b.com" "SecurePass1")
match createUser "" -5 "nope" "short" with
| Ok v -> printfn "  %s" v
| Error errs ->
    printfn "  ALL %d errors reported:" errs.Length
    errs |> List.iter (printfn "    - %s")

// ===== LAZY EVALUATION =====

printfn "\n=== laziness ==="

let lazyComputation =
    lazy (printfn "    (computing once)"; 1 + 1)

printfn "  forcing twice:"
printfn "  first  = %d" lazyComputation.Value
printfn "  second = %d (no recompute)" lazyComputation.Value

/// Infinite Fibonacci. Note `.Value` -- the old `!a` / `a := b` deref and assign
/// operators are removed in modern F#.
let fibonacci : seq<int> =
    seq {
        let a = ref 0
        let b = ref 1
        while true do
            yield a.Value
            let next = a.Value + b.Value
            a.Value <- b.Value
            b.Value <- next
    }

printfn "  first 10 fibs              = %A" (fibonacci |> Seq.take 10 |> List.ofSeq)
printfn "  takeWhile (< 100)          = %A" (fibonacci |> Seq.takeWhile (fun x -> x < 100) |> List.ofSeq)

// ===== RAILWAY-ORIENTED PROGRAMMING =====

printfn "\n=== railway: two tracks, success and failure ==="

type Request = { Body: string }

let parseBody (req: Request) : Validation<Map<string, string>> =
    if String.IsNullOrWhiteSpace req.Body then Error [ "empty body" ]
    else
        req.Body.Split ';'
        |> Array.choose (fun pair ->
            match pair.Split('=', 2) with
            | [| k; v |] -> Some (k.Trim(), v.Trim())
            | _ -> None)
        |> Map.ofArray
        |> Ok

let requireField field (fields: Map<string, string>) : Validation<Map<string, string>> =
    if fields.ContainsKey field then Ok fields else Error [ sprintf "missing field: %s" field ]

let processRequest req =
    result {
        let! fields = parseBody req
        let! fields = requireField "name" fields
        let! fields = requireField "email" fields
        return sprintf "accepted %d fields" fields.Count
    }

printfn "  good request               = %A" (processRequest { Body = "name=ada; email=a@b.com" })
printfn "  missing a field            = %A" (processRequest { Body = "name=ada" })
printfn "  empty body                 = %A" (processRequest { Body = "" })

// ===== CONTINUATION PASSING =====

printfn "\n=== continuation passing ==="

/// CPS lets the caller decide what "done" means -- here, early exit.
let findFirstCps predicate xs onFound onMissing =
    let rec go = function
        | [] -> onMissing ()
        | x :: rest -> if predicate x then onFound x else go rest
    go xs

printfn "  found                      = %s"
    (findFirstCps (fun x -> x > 3) [ 1..5 ] (sprintf "found %d") (fun () -> "nothing matched"))
printfn "  not found                  = %s"
    (findFirstCps (fun x -> x > 99) [ 1..5 ] (sprintf "found %d") (fun () -> "nothing matched"))

// ===== WHEN MUTATION IS RIGHT =====

printfn "\n=== local mutation that cannot escape ==="

/// Group runs of equal adjacent elements. Mutable inside, immutable at the edge.
let groupAdjacent (xs: 'a list) : 'a list list =
    let out = ResizeArray()
    let mutable current = ResizeArray()
    for x in xs do
        if current.Count > 0 && x <> current[current.Count - 1] then
            out.Add (List.ofSeq current)
            current <- ResizeArray()
        current.Add x
    if current.Count > 0 then out.Add (List.ofSeq current)
    List.ofSeq out                      // frozen on the way out

printfn "  groupAdjacent              = %A" (groupAdjacent [ 1; 1; 2; 3; 3; 3; 1 ])
printfn "\nThe test is ESCAPE: mutable state that never leaves the function is an"
printfn "implementation detail; mutable state in a return value is a design decision."
