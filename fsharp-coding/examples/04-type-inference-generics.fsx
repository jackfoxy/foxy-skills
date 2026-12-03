/// Type inference, generics, and static constraints.
/// Demonstrates: Hindley-Milner inference, the value restriction, generic
/// functions, SRTP/inline generic math, constraints, phantom types.
///   dotnet fsi 04-type-inference-generics.fsx

// ===== BASIC TYPE INFERENCE =====

// Inferred as int -> int -> int (from + operator)
let add x y = x + y

// Inferred as 'a -> 'a (polymorphic identity)
let identity x = x

// Inferred as 'a -> 'a -> bool (from = operator, works for any comparable type)
let isEqual x y = x = y

// Inferred as ('a -> 'b) -> 'a -> 'b (higher-order, fully polymorphic)
let apply f x = f x

// Inferred as ('a -> 'b) -> ('b -> 'c) -> ('a -> 'c) (composition)
let compose f g x = f (g x)

// ===== EXPLICIT ANNOTATIONS FOR CLARITY =====

let explicitAdd (x : int) (y : int) : int = x + y

let genericMap (f : 'a -> 'b) (xs : 'a list) : 'b list = List.map f xs

let pipeRight (x : 'a) (f : 'a -> 'b) : 'b = f x  // Like |>

// ===== VALUE RESTRICTION: SOLVING MONOMORPHISM =====

// Problem: This would lock to a concrete type without annotation
// let emptyList = []  // Error: would be inferred as 'a list but non-function

// Solution 1: Annotate
let emptyListInt : list<int> = []

// Solution 2: Wrap in function
let makeEmptyList () = []

// Solution 3: Partial application
let prependTo xs x = x :: xs  // Inferred as 'a -> 'a list -> 'a list

// Solution 4: Use a ref (mutable state requires explicit type)
let mutableRef : int option ref = ref None

// ===== GENERIC COLLECTIONS =====

type Container<'T> = {
    Items : 'T list
    Count : int
}

let emptyContainer<'T> : Container<'T> = { Items = []; Count = 0 }

let addItem (container : Container<'T>) (item : 'T) : Container<'T> =
    { container with Items = item :: container.Items; Count = container.Count + 1 }

// Inference works across type parameters
let bag : Container<string> = emptyContainer
let bag2 = addItem bag "hello"  // Type of bag2 inferred as Container<string>

// ===== OVERLOAD RESOLUTION =====

// Same function name, type inferred from context
let parseNumber (s : string) : Option<int> =
    match System.Int32.TryParse s with
    | true, n -> Some n
    | _ -> None

let parseFloat (s : string) : Option<float> =
    match System.Double.TryParse s with
    | true, f -> Some f
    | _ -> None

// Operator overloading: type inferred from operand types
let intSum = 1 + 2              // int
let floatSum = 1.0 + 2.0        // float
let stringConcat = "a" + "b"    // string (via op_Addition)

// Generic comparison: works for any comparable type.
// Named `smaller` rather than `min` so it does not shadow the prelude's `min`.
let smaller x y = if x < y then x else y

let minInt = smaller 5 10              // int
let minStr = smaller "apple" "banana"  // string -- note this is a VALUE, not a function
let minTuple = smaller (1, "a") (2, "z")  // tuple, compared lexicographically

// ===== STATIC CONSTRAINTS: Inline Functions =====

// Inline functions allow compile-time constraint checking
let inline negate x = -x       // Works with any type supporting negation

// CAREFUL: the literal `1` is an int, so this is int -> int despite `inline`.
let inline increment x = x + 1

// Genuinely generic: GenericOne adapts to the operand type.
let inline incrementAny x = x + LanguagePrimitives.GenericOne

let inline zero () = LanguagePrimitives.GenericZero  // Generic zero

let inline one () = LanguagePrimitives.GenericOne    // Generic one

// Generic sum: works for any type with + operator
let inline sum xs =
    xs
    |> Seq.fold (+) (zero ())

// The same constraint written out explicitly. Usually you let inference infer
// this, but spelling it out is how you read SRTP signatures in error messages.
let inline addPair (a: ^T) (b: ^T) : ^T when ^T: (static member (+): ^T * ^T -> ^T) =
    a + b

// ===== CONSTRAINED GENERIC TYPES =====

// Equality constraint: type must support =
let canEqual<'T when 'T : equality> (x : 'T) (y : 'T) : bool =
    x = y

// Comparison constraint: type must support <, >, etc.
let minBy<'T when 'T : comparison> (xs : 'T list) : 'T option =
    xs |> List.fold (fun acc x -> match acc with None -> Some x | Some m -> Some (min m x)) None

// Not null constraint: for reference types
// Renamed from `isNull` to avoid shadowing the prelude function of that name.
let isNullRef<'T when 'T : not struct> (x : 'T) : bool =
    obj.ReferenceEquals(x, null)

// Struct constraint: stack-allocated only
// Renamed from `sizeof` to avoid shadowing the prelude operator of that name.
let marshalSize<'T when 'T : struct> () : int =
    System.Runtime.InteropServices.Marshal.SizeOf<'T>()

// ===== PHANTOM TYPES: Compile-Time Safety =====

// Use type parameters that don't appear in the value
type Tagged<'Tag, 'T> = Tagged of 'T

type UserId = class end
type AdminId = class end
type ProductId = class end

let makeUserId (id : int) : Tagged<UserId, int> = Tagged id
let makeAdminId (id : int) : Tagged<AdminId, int> = Tagged id
let makeProductId (id : int) : Tagged<ProductId, int> = Tagged id

let useAsUser (Tagged id : Tagged<UserId, int>) = printfn "User %d" id

let demo_phantom () =
    let userId = makeUserId 123
    let adminId = makeAdminId 456

    useAsUser userId      // ✓ Correct
    // useAsUser adminId   // ✗ Compile error: type mismatch

// ===== TYPE INFERENCE WITH PIPELINES =====

// Type flows left-to-right; each stage constrains the next
let pipelineDemo =
    [1; 2; 3; 4; 5]
    |> List.filter (fun x -> x > 2)      // List.filter<int>
    |> List.map (fun x -> x * 2)         // List.map<int, int>
    |> List.fold (+) 0                   // List.fold<int>
    // Result: int

// ===== RECURSIVE TYPES WITH TYPE PARAMETERS =====

type Tree<'a> =
    | Leaf of 'a
    | Branch of left: Tree<'a> * right: Tree<'a>

let rec height tree =
    match tree with
    | Leaf _ -> 1
    | Branch (l, r) -> 1 + max (height l) (height r)
// height : Tree<'a> -> int (inferred)

let rec map f tree =
    match tree with
    | Leaf x -> Leaf (f x)
    | Branch (l, r) -> Branch (map f l, map f r)
// map : ('a -> 'b) -> Tree<'a> -> Tree<'b> (inferred)

// ===== ACTIVE PATTERNS WITH TYPE NARROWING =====

let (|Parse|_|) (s : string) : int option =
    match System.Int32.TryParse s with
    | true, n -> Some n
    | _ -> None

let processString s =
    match s with
    | Parse n -> sprintf "Got number %d" n  // n : int (narrowed from 's' context)
    | _ -> sprintf "Not a number"

// ===== GENERIC HELPERS =====

// Get the first element of a list (generic over element type)
let head (xs : 'a list) : 'a option =
    match xs with
    | [] -> None
    | x :: _ -> Some x

// NOTE: an earlier draft of this file redefined `let (|>) x f = f x` "to show
// what the pipe does". Don't -- shadowing a prelude operator breaks every later
// use in the file and the error lands far from the cause. It is already in
// FSharp.Core; read it, don't redeclare it.

// Map over nested optionals
let optionMap f x =
    match x with
    | Some y -> Some (f y)
    | None -> None

let nestedResult = Some 5 |> optionMap (fun x -> x * 2)  // Some 10

// ===== PARTIAL APPLICATION AND GENERALIZATION =====

let add1 = add 1              // int -> int, partially applied
let sumFrom = List.fold add    // int -> int list -> int (seed first, then the list)

// Generic filter and reduce
let filter predicate xs = List.filter predicate xs  // 'a fully inferred from usage

let count xs = List.length xs  // Always returns int, works with 'a list

// ===== DEMO =====

let demo () =
    printfn "=== basic inference ==="
    printfn "  add 2 3            = %d" (add 2 3)
    printfn "  identity \"hello\"   = %s" (identity "hello")
    printfn "  isEqual 5 5        = %b" (isEqual 5 5)
    printfn "  compose            = %d" (compose ((+) 1) ((*) 2) 5)   // (5*2)+1
    printfn "  apply              = %d" (apply ((+) 10) 5)

    printfn "\n=== value restriction, solved four ways ==="
    printfn "  annotated empty    = %A" (emptyListInt: int list)
    printfn "  wrapped in a fn    = %A" (makeEmptyList (): int list)
    printfn "  partially applied  = %A" (prependTo [2; 3] 1)
    printfn "  annotated ref      = %A" mutableRef.Value

    printfn "\n=== generic containers ==="
    printfn "  bag2               = %A" bag2
    printfn "  addItem to ints    = %A" (addItem (emptyContainer: Container<int>) 7)

    printfn "\n=== generic comparison (one function, many types) ==="
    printfn "  smaller 5 10       = %d" minInt
    printfn "  smaller strings    = %s" minStr
    printfn "  smaller tuples     = %A" minTuple
    printfn "  smaller \"zebra\" \"apple\" = %s" (smaller "zebra" "apple")

    printfn "\n=== inline + LanguagePrimitives: ONE definition, many numeric types ==="
    printfn "  sum ints           = %d" (sum [1; 2; 3; 4; 5])
    printfn "  sum floats         = %g" (sum [1.5; 2.5])
    printfn "  sum decimals       = %M" (sum [1.5m; 2.5m])
    printfn "  negate             = %d / %g" (negate 5) (negate 1.5)
    printfn "  increment (int-only)= %d" (increment 41)
    printfn "  incrementAny        = %d / %g / %M"
        (incrementAny 41) (incrementAny 1.5) (incrementAny 1.5m)
    printfn "  addPair            = %d" (addPair 2 3)

    printfn "\n=== constraints ==="
    printfn "  canEqual 5 5       = %b" (canEqual 5 5)
    printfn "  minBy over a list  = %A" (minBy [3; 1; 2])
    printfn "  isNullRef on a str = %b" (isNullRef "x")
    printfn "  marshalSize<int>   = %d bytes" (marshalSize<int> ())

    printfn "\n=== phantom types: same runtime value, incompatible types ==="
    demo_phantom ()

    printfn "\n=== recursive generic types ==="
    let tree = Branch (Leaf 1, Branch (Leaf 2, Leaf 3))
    printfn "  height             = %d" (height tree)
    printfn "  map (*10)          = %A" (map ((*) 10) tree)

    printfn "\n=== pipelines and partial application ==="
    printfn "  pipelineDemo       = %d" pipelineDemo
    printfn "  add1 / sumFrom     = %d / %d" (add1 41) (sumFrom 0 [1; 2; 3])
    printfn "  head / count       = %A / %d" (head [9; 8]) (count [9; 8])
    printfn "  optionMap          = %A" nestedResult

    printfn "\n=== active pattern narrowing ==="
    printfn "  \"42\"               = %s" (processString "42")
    printfn "  \"hello\"            = %s" (processString "hello")

demo ()
