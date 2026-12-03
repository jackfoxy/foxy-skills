/// Type inference, generics, and static constraints
/// Demonstrates: Hindley-Milner inference, generic functions, constraints, overload resolution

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

// Generic comparison: works for any comparable type
let min x y = if x < y then x else y

let minInt = min 5 10           // int
let minStr = min "apple" "banana"  // string
let minTuple = min (1, "a") (2, "z")  // tuple

// ===== STATIC CONSTRAINTS: Inline Functions =====

// Inline functions allow compile-time constraint checking
let inline negate x = -x       // Works with any type supporting negation

let inline increment x = x + 1  // Works with any numeric type

let inline zero () = LanguagePrimitives.GenericZero  // Generic zero

let inline one () = LanguagePrimitives.GenericOne    // Generic one

// Generic sum: works for any type with + operator
let inline sum xs =
    xs
    |> Seq.fold (+) (zero ())

// ===== CONSTRAINED GENERIC TYPES =====

// Equality constraint: type must support =
let canEqual<'T when 'T : equality> (x : 'T) (y : 'T) : bool =
    x = y

// Comparison constraint: type must support <, >, etc.
let minBy<'T when 'T : comparison> (xs : 'T list) : 'T option =
    xs |> List.fold (fun acc x -> match acc with None -> Some x | Some m -> Some (min m x)) None

// Not null constraint: for reference types
let isNull<'T when 'T : not struct> (x : 'T) : bool =
    obj.ReferenceEquals(x, null)

// Struct constraint: stack-allocated only
let sizeof<'T when 'T : struct> () : int =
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

// Reverse-apply composition (useful for custom operators)
let (|>) x f = f x  // This is the built-in pipe operator

// Map over nested optionals
let optionMap f x =
    match x with
    | Some y -> Some (f y)
    | None -> None

let nestedResult = Some 5 |> optionMap (fun x -> x * 2)  // Some 10

// ===== PARTIAL APPLICATION AND GENERALIZATION =====

let add1 = add 1          // Inferred as: int -> int (partially applied)
let addMany = List.fold add  // Inferred as: ('a list -> 'a -> 'a) -> ('a list -> 'a) with 'a : zero

// Generic filter and reduce
let filter predicate xs = List.filter predicate xs  // 'a fully inferred from usage

let count xs = List.length xs  // Always returns int, works with 'a list

// ===== DEMO =====

let demo () =
    // Basic inference
    printfn "add 2 3 = %d" (add 2 3)
    printfn "identity 'hello' = %s" (identity "hello")
    printfn "isEqual 5 5 = %b" (isEqual 5 5)

    // Generic sum (inferred from list element type)
    let intList = [1; 2; 3; 4; 5]
    printfn "sum of %A = %d" intList (sum intList)

    // Phantom types (compile-time safety)
    demo_phantom ()

    // Trees
    let tree = Branch (Leaf 1, Branch (Leaf 2, Leaf 3))
    printfn "Tree height: %d" (height tree)

    // Comparisons
    printfn "min 10 5 = %d" (min 10 5)
    printfn "min 'zebra' 'apple' = %s" (minStr "zebra" "apple")

    // Active pattern narrowing
    printfn "Process '42': %s" (processString "42")
    printfn "Process 'hello': %s" (processString "hello")
