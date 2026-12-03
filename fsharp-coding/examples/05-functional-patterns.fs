/// Functional patterns: pipelines, composition, immutability, and pure functions
/// Demonstrates: data transformation, functional operators, composition, partial application

// ===== BASIC PIPELINES =====

let pipeline_basic =
    [1; 2; 3; 4; 5]
    |> List.filter (fun x -> x % 2 = 1)  // Keep odd numbers: [1; 3; 5]
    |> List.map (fun x -> x * x)         // Square them: [1; 9; 25]
    |> List.fold (+) 0                   // Sum them: 35

// ===== CUSTOM OPERATORS FOR READABILITY =====

let (<<) f g x = f (g x)  // Function composition (backward)
let (>>) f g x = g (f x)  // Function composition (forward)

// Using composition to build transformation pipelines
let isOdd x = x % 2 <> 0
let square x = x * x
let double x = x * 2

let oddSquareDouble = isOdd >> square >> double

// Apply to a list
let transformed = [1; 2; 3; 4; 5] |> List.filter isOdd |> List.map (square >> double)
// Result: [2; 18; 50] (squares doubled)

// ===== PARTIAL APPLICATION =====

let curry f x y = f (x, y)
let uncurry f (x, y) = f x y

let add x y = x + y
let addFive = add 5  // Partial application: int -> int

let results = [1; 2; 3] |> List.map addFive  // [6; 7; 8]

// Practical partial application in data pipelines
let replace (old : string) (replacement : string) (s : string) =
    s.Replace(old, replacement)

let replaceSpaces = replace " " "_"
let replaceHyphens = replace "-" "_"

let filenames = ["my file.txt"; "my-document.pdf"; "another file.doc"]
let normalized =
    filenames
    |> List.map (replaceSpaces >> replaceHyphens)
// Result: ["my_file.txt"; "my_document.pdf"; "another_file.doc"]

// ===== IMMUTABILITY AND NON-DESTRUCTIVE UPDATES =====

type Point = { X : float; Y : float }

let p1 = { X = 1.0; Y = 2.0 }
let p2 = { p1 with X = 5.0 }  // Create new point, preserve Y
let p3 = { p1 with X = 3.0; Y = 4.0 }  // Update multiple fields

// Working with immutable collections
let numbers = [1; 2; 3]
let extended = numbers @ [4; 5]  // Concatenation creates new list

let head :: tail = numbers  // Pattern match to decompose
let prepended = 0 :: numbers  // Prepend creates new list

// ===== FOLD PATTERNS =====

// Left fold: accumulate from left to right
let sumWithFold xs = List.fold (fun acc x -> acc + x) 0 xs
let productWithFold xs = List.fold (fun acc x -> acc * x) 1 xs
let reverseWithFold xs = List.fold (fun acc x -> x :: acc) [] xs

// Right fold: accumulate from right to left (useful for lazy evaluation)
let concatWithFoldRight xs = List.foldBack (fun x acc -> sprintf "%s%d" acc x) xs ""

// Building complex structures through folding
type Histogram = Map<int, int>

let buildHistogram (xs : int list) : Histogram =
    xs
    |> List.fold (fun histogram x ->
        let count = histogram |> Map.tryFind x |> Option.defaultValue 0
        histogram |> Map.add x (count + 1))
        Map.empty

// ===== MONADIC COMPOSITION (USING RESULT) =====

type Validation<'T> = Result<'T, string list>

let validate name age : Validation<string> =
    result {
        if System.String.IsNullOrEmpty name then
            return! Error ["Name is required"]
        elif age < 0 || age > 150 then
            return! Error ["Age must be between 0 and 150"]
        else
            return sprintf "%s is %d years old" name age
    }

// Chain multiple validations
let validateEmail email : Validation<string> =
    result {
        if email.Contains("@") && email.Contains(".") then
            return email
        else
            return! Error ["Invalid email format"]
    }

let validatePassword password : Validation<string> =
    result {
        if password.Length < 8 then
            return! Error ["Password must be at least 8 characters"]
        elif not (password |> Seq.exists Char.IsUpper) then
            return! Error ["Password must contain an uppercase letter"]
        else
            return "Password is strong"
    }

// Accumulate multiple validation errors
let validateUser name age email password : Validation<unit> =
    result {
        let! _ = validate name age
        let! _ = validateEmail email
        let! _ = validatePassword password
        return ()
    }

// ===== LAZY EVALUATION =====

let lazyComputation = lazy (
    printfn "Computing expensive value..."
    1 + 1
)

// Force evaluation with .Value
let result = lazyComputation.Value  // Prints message, returns 2

// Lazy sequences for memory efficiency
let fibonacci : seq<int> =
    seq {
        let a = ref 0
        let b = ref 1
        while true do
            yield !a
            let temp = !a + !b
            a := !b
            b := temp
    }

// Take only what's needed
let firstTenFibs = fibonacci |> Seq.take 10 |> List.ofSeq
// [0; 1; 1; 2; 3; 5; 8; 13; 21; 34]

// ===== RAILWAY-ORIENTED PROGRAMMING =====

// Two-track model: success (Ok) or failure (Error)

let parseJson (json : string) : Validation<System.Collections.Generic.Dictionary<string, obj>> =
    try
        let dict = System.Collections.Generic.Dictionary<string, obj>()
        // Simulated parsing
        Ok dict
    with
    | ex -> Error [ex.Message]

let validateJsonStructure (dict : System.Collections.Generic.Dictionary<string, obj>) : Validation<bool> =
    if dict.Count > 0 then Ok true
    else Error ["JSON structure is empty"]

let processRequest json =
    result {
        let! dict = parseJson json
        let! _ = validateJsonStructure dict
        return sprintf "Processed %d fields" dict.Count
    }

// ===== APPLICATIVE AND FUNCTOR PATTERNS =====

let map2 f a b =
    match a, b with
    | Ok x, Ok y -> Ok (f x y)
    | Error e1, Error e2 -> Error (e1 @ e2)
    | Error e, _ | _, Error e -> Error e

let map3 f a b c =
    match a, b, c with
    | Ok x, Ok y, Ok z -> Ok (f x y z)
    | _ -> Error ["One or more validations failed"]

// Use applicative style
let createUser name age : Validation<string> =
    map3
        (fun n a _ -> sprintf "User: %s, Age: %d" n a)
        (validate name age)
        (validateEmail "test@example.com")
        (validatePassword "SecurePassword123")

// ===== TRANSDUCERS / REDUCERS (ADVANCED) =====

// Stateful transformation that stops early
type Transducer<'T, 'U> = ('U -> 'T -> 'U) -> 'U -> 'T seq -> 'U

let take n : Transducer<'T, 'U> =
    fun reduce init xs ->
        let count = ref 0
        xs
        |> Seq.fold (fun acc x ->
            if !count < n then
                incr count
                reduce acc x
            else
                acc) init

let drop n : Transducer<'T, 'U> =
    fun reduce init xs ->
        let count = ref 0
        xs
        |> Seq.fold (fun acc x ->
            if !count < n then
                incr count
                acc
            else
                reduce acc x) init

// ===== CONTINUATION PASSING STYLE (CPS) =====

let callCC (f : ('T -> 'U) -> 'U) : 'U =
    f id

let example_cps =
    callCC (fun escape ->
        let result = [1; 2; 3; 4; 5]
        let found =
            result
            |> List.tryFind (fun x -> x = 3)
        match found with
        | Some x -> escape x
        | None -> 0
    )
// Result: 3

// ===== DEMO =====

let demo () =
    // Basic pipelines
    printfn "Pipeline result: %d" pipeline_basic

    // Partial application
    printfn "Filenames: %A" normalized

    // Fold patterns
    printfn "Sum: %d" (sumWithFold [1; 2; 3; 4; 5])
    printfn "Histogram: %A" (buildHistogram [1; 2; 2; 3; 3; 3])

    // Validation
    match validateUser "Alice" 30 "alice@example.com" "SecurePassword123" with
    | Ok () -> printfn "User is valid"
    | Error errors -> printfn "Validation errors: %A" errors

    // Lazy sequences
    printfn "First 10 Fibonacci: %A" firstTenFibs

    // Railway-oriented
    match processRequest "{}" with
    | Ok msg -> printfn "%s" msg
    | Error errs -> printfn "Errors: %A" errs

    // Continuation
    printfn "CPS result: %d" example_cps
