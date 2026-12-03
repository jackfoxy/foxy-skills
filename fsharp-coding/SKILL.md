---
name: fsharp-coding
description: Expert F# development for type-safe, functional code across the full F# language. Covers pattern matching, discriminated unions, records, active patterns, computation expressions, async/task workflows, units of measure, file-order-aware modules, type inference, generics, AST analysis, and minimalist .NET interop (I/O, HTTP, Fable). Use when writing F#, debugging type/compiler errors, designing domain models, analyzing F# code structure, or building F# scripts and browser code.
user-invocable: true
disable-model-invocation: false
---

# fsharp-coding

Companion skills: [fsharp-stdlib](../fsharp-stdlib/SKILL.md) (FSharp.Core modules), [fsharp-collections](../fsharp-collections/SKILL.md) (List/Array/Seq/Map/Set), [fsharp-stdlib-patterns](../fsharp-stdlib-patterns/SKILL.md) (recipes, tricks, pitfalls).

Targets .NET 10 / F# 10 (FSharp.Core 10.1.0.0), pinned by `global.json`. The five scripts in [examples/](examples/) are executed and verified against it — see [examples/README.md](examples/README.md) for what they cover and which bugs they used to contain.

Summary
Write expert-level, idiomatic F# code leveraging the Hindley-Milner type system, algebraic data types, and functional patterns. Deep knowledge of F# AST structure, type inference, and compilation model. Minimal, boundary-focused .NET interop (I/O, HTTP, JavaScript).

When to Use
Writing new F# modules, scripts (.fsx), domain models, or algorithms.
Debugging F# compiler errors, type inference issues, file ordering issues, or active pattern/computation expression bugs.
Designing domain types using discriminated unions, records, options, results, and units of measure.
Writing asynchronous or concurrent F# code with async and task computation expressions.
Doing basic I/O, HTTP client calls, or Fable/JavaScript interop in F#.
Core F# Practices
1. Respect File Ordering and Scoping
F# compiles files top-to-bottom in .fsproj order and resolves declarations from top to bottom within a file.

Place foundational types and helper modules above dependent modules in .fsproj.
Use module declarations for static functions and values, and namespace when grouping types and modules.
Use [<AutoOpen>] sparingly for core domain types or operators so callers do not need repetitive opens.
Use signature files (.fsi) when hiding internal representations or enforcing an explicit public API boundary.
2. Model Domains with Algebraic Data Types
Prefer expressive, illegal-state-unrepresentable types over loosely typed primitives or strings.

Use discriminated unions (DUs) for mutually exclusive states, choices, AST nodes, and tagged errors.
Use records for immutable data aggregates; use { record with Field = value } for non-destructive updates and [<Struct>] when allocation or cache locality matters.
Use option (Some / None) for missing values and Result<'T, 'Error> (Ok / Error) for recoverable domain failures.
Use units of measure ([<Measure>]) for physical quantities, currencies, or dimensional safety, converting explicitly between units.
[<Measure>] type usd
[<Measure>] type eur

type OrderId = OrderId of string

type PaymentMethod =
    | Card of last4: string
    | BankTransfer of iban: string

type OrderError =
    | EmptyCart
    | InvalidAmount of float<usd>

type Order = {
    Id: OrderId
    Total: float<usd>
    Payment: PaymentMethod
}
3. Write Exhaustive Pattern Matching
Treat pattern matching as a primary control-flow tool rather than a chain of if/elif checks.

Match on DUs, tuples, lists, arrays, records, literals, and guards (when) with exhaustive branches.
Avoid wildcard catch-alls (_) on DUs when adding a new case should force compiler checks across match sites.
Use active patterns (single-case (|ParseInt|_|), partial (|Even|Odd|), or parameterized (|DivisibleBy|_|)) to encapsulate parsing, classification, or decomposition cleanly.
let (|Positive|Zero|Negative|) n =
    if n > 0 then Positive
    elif n = 0 then Zero
    else Negative

let describeNumber n =
    match n with
    | Positive -> "positive"
    | Zero -> "zero"
    | Negative -> "negative"
4. Leverage Functional Pipelines, Collections, and Generics
Favor immutability, composition, and pure transformations over mutable state.

Use |> (forward pipe), <| (backward pipe), >> (forward composition), and << (backward composition) to keep data flow readable.
Choose collections intentionally: list (immutable singly-linked, prepend/pattern match), array (contiguous mutable/indexed, high throughput), seq (lazy/streaming evaluation), Map, and Set.
Keep functions generic ('a, 'b) and let Hindley-Milner type inference work; add explicit type annotations at public boundaries or when resolving overload ambiguity.
Isolate mutable variables or ResizeArray strictly inside local loops or performance-critical algorithms.
5. Master Computation Expressions and Async/Task
Use computation expressions to structure effects, sequences, state, and custom control flow cleanly.

Use task { ... } for standard .NET asynchronous I/O and interop that integrates directly with Task<'T> / Task.
Use async { ... } for F#-native async workflows, cancellation token propagation, or workflows that need F# async combinators (Async.Parallel, Async.Choice).
Use seq { ... } with yield and yield! for lazy sequences and result { ... } or custom computation expressions when chaining fallible operations.
6. Keep Interop Focused on Basic I/O, HTTP, and JS
Keep external boundary code thin and translate external results into F# domain types (Result, Option, DUs) immediately.

Basic I/O: Read and write text or lines with System.IO.File (ReadAllTextAsync, WriteAllTextAsync, ReadLines) and write console output with printfn / Console.ReadLine. Wrap file errors in Result at the boundary.
HTTP: Reuse a shared System.Net.Http.HttpClient instance rather than instantiating one per request, send requests inside task { ... }, check status codes explicitly (EnsureSuccessStatusCode or pattern match status), and parse JSON into typed records or DUs.
JavaScript (Fable): When targeting JS via Fable, use Fable bindings and attributes ([<Import>], [<Emit>], Fable.Core.JS) to call JS APIs or browser/Node globals cleanly, and keep JS-specific types confined to interop modules rather than leaking obj or jsNative across core domain logic.
7. Structure Tooling, Scripts, and Tests
Use .fsx scripts with #r and #load for rapid exploration and REPL/FSI workflows (dotnet fsi).
Keep pure business logic in separate modules from I/O, HTTP, or JS interop so unit tests run deterministically without network or filesystem mocks everywhere.
Format F# code consistently (such as with Fantomas conventions: 4-space indentation, clear pipe alignment, explicit type annotations where helpful).
8. Master Type Inference and Generics
F# uses Hindley-Milner type inference to deduce types from usage; understand when inference works, when it fails, and how to guide the compiler.

Explicit type annotations at function signatures and public boundaries aid readability and constrain inference.
Implicit generics are preferred for internal helpers; use 'a, 'b, etc. and let the compiler generalize.
Type constraints ([<Constraint>], ^T) enforce structural requirements on generic types (e.g., static member constraints for operators).
Value restriction: a non-function value like let x = [] must be annotated or written as let x = [] : list<'a>; otherwise it locks to a concrete type.
Annotation precedence: explicit :> casts and type annotations override inference at the point of use; use them to disambiguate overloads or guide module exports.
9. Understand F# AST and Compiler Phases
F# compilation proceeds through parsing, type-checking, and code generation. Understanding AST node types aids debugging and metaprogramming.

Expression nodes (SynExpr): Cover literals, identifiers, applications, lambdas, let-bindings, pattern matching, computation expressions, ranges, and special forms.
Pattern nodes (SynPat): Match literals, wildcards, records, lists, tuples, active patterns, and type tests.
Type definitions (SynTypeDefn): Cover modules, types, discriminated unions, records, classes, and interfaces.
Attributes and metadata: Applied via [<Attr>]; affect compilation (e.g., [<RequireQualifiedAccess>], [<Struct>]), documentation, or reflection.
See references/ast.md for full node taxonomy and references/type-system.md for inference details.
10. Leverage Advanced Pattern Matching and Active Patterns
Pattern matching is exhaustive and compositional; invest in expressive patterns to reduce branching and improve type safety.

Parameterized active patterns (|Pattern|_| with arguments) encapsulate complex decomposition; reuse across match sites.
Partial active patterns return Option for conditional decomposition.
Multi-case active patterns (|A|B|C|) cover a closed set of outcomes without Option overhead.
Chained and nested patterns compose multiple decompositions; keep patterns readable by extracting complex ones into named helpers.
Gotchas
Order of declarations: F# does not allow forward references to functions or types defined later in the same file or in a later file. Move shared helpers or types earlier.
Indentation sensitivity: Offside rules govern if/then/else, match, let, and computation expression blocks. Keep consistent indentation and avoid mixing tabs and spaces.
Value restriction: Generic values must be syntactic functions (taking at least one argument) or generalized properly; a non-function value like let emptyList = [] or let noop = id may get locked to a concrete type if not annotated or written as a function.
Mutable capture in closures: Capturing a mutable local inside a lambda or sequence can surprise callers if the loop variable mutates; bind a fresh immutable let value per iteration when capturing values.
Overusing obj or null: Avoid null and obj in F# domain code. Use Option or Result for absence/failure and discriminated unions or generics instead of untyped objects.
Type inference ambiguity: Heavily overloaded operations (e.g., + for int, float, decimal) may require explicit type hints or unit annotations to resolve.
Computation expression return type: Different computation expressions (async, seq, task, result) have distinct monadic semantics; ensure the return value aligns with the CE's type.
