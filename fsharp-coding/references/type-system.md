# F# Type System and Inference Guide

## Hindley-Milner Type Inference

F# uses a variant of the Hindley-Milner (HM) type system, extended with features like subtyping, overloading, and implicit conversions. Understanding the inference algorithm helps predict when types are inferred vs. when explicit annotations are needed.

### Core Inference Rules

**Constant Inference**: Literals are assigned concrete types unless overloaded.
```fsharp
let x = 42        // x : int
let y = 3.14      // y : float
let z = "hello"   // z : string
```

**Function Inference**: The return type is inferred from the body; parameters may need annotation to resolve ambiguity.
```fsharp
let add x y = x + y  // add : int -> int -> int (inferred from +)
let id x = x         // id : 'a -> 'a (generic)
```

**Application Inference**: When a function is applied, its parameter type constrains the argument; the result type is the function's return type.
```fsharp
let result = List.map (fun x -> x + 1) [1; 2; 3]  // result : int list
```

**Let-Binding Generalization**: After inferring the type of a let-binding, the compiler generalizes free type variables to make the binding polymorphic (unless value restriction applies).
```fsharp
let id x = x                 // id : 'a -> 'a
let compose f g x = f (g x)  // compose : ('b -> 'c) -> ('a -> 'b) -> ('a -> 'c)
```

### Value Restriction

A non-function value cannot be polymorphic; it must be monomorphic or annotated. This prevents unsoundness with mutable state.

**Problematic**:
```fsharp
let emptyList = []              // Error: would be generalized to 'a list, but non-function
let noop = id                   // Error: similarly, noop would be ('a -> 'a), but non-function
let mutable ref = ref None      // Error: ref would be 'a option ref, but mutable
```

**Solutions**:
```fsharp
let emptyList : list<'a> = []                    // Explicit annotation
let emptyList () = []                            // Wrap in function
let noop : 'a -> 'a = fun x -> x                 // Explicit annotation
let mutable ref : int option ref = ref None     // Explicit annotation
```

### Implicit Generalization Pitfalls

**Captured variables**: A function that captures a type variable may not generalize as expected.
```fsharp
let makeAdder () = fun x y -> x + y              // makeAdder : unit -> ('a -> 'a -> 'a)
let f = makeAdder ()                             // f : int -> int -> int (resolved by first use)
```

The first call to `f` determines the type of `+`, which locks `int`. Subsequent type expectations must match.

## Type Constraints and Static Constraints

### Structural Constraints (trait constraints)

Constraints on type parameters enforce that a type supports certain operations or members.

**Equality Constraint**:
```fsharp
let canEqual x y : bool where 'a : equality = x = y
let contains item list : bool where 'a : equality = List.contains item list
```

Equality types include int, string, bool, records, unions, and types that don't contain function or reference types.

**Comparison Constraint**:
```fsharp
let minOf x y : 'a where 'a : comparison = if x < y then x else y
let sort items : list<'a> where 'a : comparison = List.sortBy id items
```

**Member Constraint (Static Members)**:
```fsharp
let inline add x y : ^a = x + y  // ^a supports + operator
let inline zero () : ^a = LanguagePrimitives.GenericZero  // ^a has GenericZero
```

Inline functions and static constraints allow generic numeric code.

**Struct Constraint**:
```fsharp
let inline size (x : ^a when ^a : struct) : int = sizeof<^a>
```

**Reference Type Constraint**:
```fsharp
let isNull x : bool when 'a : not struct = isNull x
```

### Implicit Type Parameters

When multiple types could satisfy an overload, F# resolves them in order of specificity:

**Base Type Resolution**:
```fsharp
let x = 1 + 2              // Resolves to int (default for +)
let y = 1.0 + 2.0          // Resolves to float (literal type hints toward float)
```

**Method Resolution**:
When a method is overloaded, the inferred parameter types guide resolution.
```fsharp
System.Console.WriteLine(42)      // WriteLine(int)
System.Console.WriteLine(3.14)    // WriteLine(float)
System.Console.WriteLine("hi")    // WriteLine(string)
```

**Active Pattern Resolution**:
```fsharp
let (|IsEven|IsOdd|) n =
    if n % 2 = 0 then IsEven else IsOdd

match 10 with
| IsEven -> ...  // Type of 10 is inferred as int from % operator
```

## Advanced Type Features

### Generic Type Parameters and Variance

Type parameters can be **covariant** (output), **contravariant** (input), or **invariant** (both).

**Covariant** (declared as `'a` in an output position):
```fsharp
type IEnumerable<'a> =
    member MoveNext : unit -> bool
    member Current : 'a   // Output position (covariant)
```

A `IEnumerable<Derived>` can be used where `IEnumerable<Base>` is expected.

**Contravariant** (declared as `'a` in an input position):
```fsharp
type IComparer<'a> =
    member Compare : x:'a * y:'a -> int  // Input position (contravariant)
```

A `IComparer<Base>` can compare `Derived` values.

**Invariant** (declared as `'a` when both input and output):
```fsharp
type IList<'a> =
    member Item : int -> 'a      // Output (covariant)
    member Item : int * 'a -> () // Input (contravariant)
    // Result: invariant
```

A `IList<int>` cannot be used as `IList<obj>`.

### Phantom Types

Type parameters that don't appear in the value type, used to enforce compile-time invariants:

```fsharp
type Tagged<'Tag, 'T> = Tagged of 'T

type UserId = class end
type AdminId = class end

let makeUserId (id : int) : Tagged<UserId, int> = Tagged id
let makeAdminId (id : int) : Tagged<AdminId, int> = Tagged id

let canUseAsUser (Tagged id : Tagged<UserId, int>) = id
// canUseAsUser (makeAdminId 1)  // Error: type mismatch
```

### Recursive Type Inference

F# handles recursive types by pre-declaring the type and inferring member types.

```fsharp
type Tree<'a> =
    | Leaf of 'a
    | Branch of Tree<'a> * Tree<'a>

let rec height tree =
    match tree with
    | Leaf _ -> 1
    | Branch (l, r) -> 1 + max (height l) (height r)
// height : Tree<'a> -> int
```

## Type Annotations and Explicit Generalization

### When to Annotate

**Function boundaries**: Clarify intent and aid error messages.
```fsharp
let processItems (items : list<int>) : list<int> = ...
```

**Overload disambiguation**:
```fsharp
let x : float = 1 + 2  // Forces float interpretation of +
```

**Existential types** (hiding internal structure):
```fsharp
type Container = Container of list<int>  // Concrete
let makeContainer () : Container = Container [1; 2; 3]
```

**Explicit polymorphism** (rarely needed):
```fsharp
let id : 'a -> 'a = fun x -> x  // Explicitly polymorphic
```

### Type Holes and Inference Debugging

Use `_` as a type placeholder to let the compiler infer and report the type:

```fsharp
let x : _ = [1; 2; 3]           // Compiler suggests: int list
let f (x : _) = x + 1           // Compiler suggests: int
```

## Module and Namespace Type Signatures

### Explicit Signatures (.fsi files)

Signatures hide internal types and enforce explicit API contracts:

```fsharp
// Program.fs
type internal InternalType = { ... }
let processData input = ...

// Program.fsi (signature file)
val processData : string -> int
```

The signature hides `InternalType` from callers.

### Generalization at Module Boundaries

A value exported from a module is automatically generalized unless it's flagged `[<GeneralizableValue(false)>]`.

```fsharp
// In module or top-level
let cache = System.Collections.Generic.Dictionary<string, int>()  // Monomorphic (mutable)
```

## Practical Inference Patterns

### Pipeline Type Flow

Types flow left-to-right through pipes; the input type constraints the pipeline:

```fsharp
let result =
    items
    |> List.filter (fun x -> x > 0)      // 'a list -> 'a list (preserves 'a)
    |> List.map (fun x -> x * 2)         // 'a list -> 'a list (depends on *)
    |> List.fold (+) 0                   // 'a list -> 'a (from +)
// result : int (inferred from +)
```

### Generic Comparisons

Comparison operators (`<`, `>`, `=`, etc.) are overloaded; the operand types determine the comparison.

```fsharp
let cmp1 = 5 < 10              // int comparison
let cmp2 = "apple" < "banana"  // string comparison
let cmp3 = 3.14 < 2.71         // float comparison
let cmp4 = (1, "a") < (2, "b") // tuple comparison (lexicographic)
```

### Higher-Order Generics

Functions that return functions capture type variables:

```fsharp
let map2 f a b = [f a; f b]
// map2 : ('a -> 'b) -> 'a -> 'a -> list<'b>

let double x = x * 2
let result = map2 double 3 5  // result : list<int>
```

### Active Pattern Type Narrowing

Active patterns can refine type information:

```fsharp
let (|Parse|_|) (s : string) : int option =
    match System.Int32.TryParse s with
    | true, n -> Some n
    | _ -> None

let processString s =
    match s with
    | Parse n -> sprintf "Got number %d" n  // n : int (narrowed)
    | _ -> sprintf "Not a number"
```

## Common Type Errors and Resolution

| Error | Cause | Fix |
|-------|-------|-----|
| "Recursive type with no base case" | Infinite type like `'a = 'a list` | Ensure recursion has a base constructor (e.g., `None`, `Leaf`) |
| "Cannot resolve type variable" | Ambiguous generic application | Add explicit type annotation: `List.empty<int>` |
| "Value restriction" | Non-function generic value | Wrap in function or annotate: `let x : list<'a> = []` → `let x () = []` |
| "Implicit generic type variable" | Wildcard `_` inferred to specific type | Confirm type matches usage or add annotation |
| "Mutable field in record" | Mutation in invalid context | Move mutable state to `ref` or use `mutable` keyword in `type` |
| "Method overloading not resolved" | Multiple overloads match | Add explicit type or unit annotation: `int`, `()` |

## Resources

- [F# Language Guide: Types and Inference](https://learn.microsoft.com/en-us/dotnet/fsharp/language-reference/fsharp-types)
- [F# Language Specification § Type Inference](https://fsharp.org/specs/language-spec/)
- [F# and ML Type Systems](https://cs.stackexchange.com/) — Academic resources on HM inference
