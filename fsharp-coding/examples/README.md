# fsharp-coding examples

Five runnable scripts demonstrating expert-level F# patterns. Each prints a labelled
trace of its own output.

## 01-domain-modeling.fsx
**Topic**: Discriminated unions, records, units of measure, and domain-driven design

- Define a shopping cart system with type-safe domain models
- Use discriminated unions for mutually exclusive states (PaymentMethod, CartError)
- Leverage units of measure ([<Measure>]) for currency without unit confusion
- Build immutable records and compose domain operations with Result
- Pretty-print domain structures

**Key Patterns**:
- Illegal-state-unrepresentable types
- Result<'T, 'Error> for error handling
- Non-destructive record updates with `with`
- Domain-focused API design

## 02-pattern-matching.fsx
**Topic**: Exhaustive pattern matching, active patterns, and sophisticated decomposition

- Write single-case active patterns for parsing ([|ParseInt|_|])
- Implement partial active patterns for classification ([|Even|Odd|])
- Create parameterized active patterns ([|DivisibleBy|_|])
- Multi-case active patterns for status code handling ([|Success|ClientError|...|])
- Exhaustive match with guards (`when`) for conditional branching
- Nested pattern matching on complex types (JSON representation)

**Key Patterns**:
- Composable active patterns
- Pattern guards for expressive matching
- Exhaustiveness checking by compiler
- JSON AST with recursive pattern matching

## 03-computation-expressions.fsx
**Topic**: Async workflows, task expressions, sequences, and custom builders

- Async workflows for concurrent and parallel operations
- Task expressions for .NET Task integration
- Lazy sequence generation with `yield` and `yield!`
- Custom computation expression builders (ResultBuilder, LoggingBuilder)
- Result CE for monadic error handling
- Combining async with result for robust error handling

**Key Patterns**:
- `async { }` for F#-native concurrent workflows
- `task { }` for .NET Task integration
- `seq { }` for lazy, infinite sequences
- Custom builders for domain-specific abstractions
- Async-result composition

## 04-type-inference-generics.fsx
**Topic**: Hindley-Milner type inference, generics, constraints, and static typing

- Understand type inference: when types are inferred vs. when annotations are needed
- Value restriction and when generalization fails
- Overload resolution and operator overloading
- Inline functions with static constraints (generic numeric operations)
- Type constraints: equality, comparison, struct, not struct
- Phantom types for compile-time safety
- Recursive generic types (Tree<'a>)

**Key Patterns**:
- Explicit annotations at boundaries and for overload disambiguation
- Partial application and function composition
- Generic helpers and collection operations
- Phantom types to encode invariants in the type system
- Constrained generics for numeric and collection operations

## 05-functional-patterns.fsx
**Topic**: Pipelines, composition, immutability, folds, validation, laziness

- Build functional pipelines with `|>`, and compose with the prelude's `>>`/`<<`
- Why `isOdd >> square` cannot type-check, and what to compose instead
- Partial application with configuration-first/subject-last ordering
- Immutability and non-destructive record update
- The fold family: `fold`, `foldBack`, `scan`, `mapFold`, `unfold`, and `Map.change`
- Validation two ways: `bind` short-circuiting vs an applicative that reports every error
- `lazy` memoization, and an infinite Fibonacci `seq` using `ref` cells with `.Value`
- Railway-oriented request processing on success/failure tracks
- Continuation passing for early exit
- Local mutation that cannot escape, frozen at the boundary

**Key patterns**:
- Pipelines as readable data transformations
- Composition for reusable, testable functions
- `bind` for dependent steps, applicative for independent ones
- Two-track (railway) model for error handling
- The escape test for when mutation is acceptable

## Running the examples

Each file is a standalone script that runs its own demo. **All five were executed
against .NET SDK 10.0.404 / FSharp.Core 10.1.0.0** and their output verified; all
five compile with **zero** diagnostics.

```bash
dotnet fsi 01-domain-modeling.fsx
dotnet fsi 02-pattern-matching.fsx
dotnet fsi 03-computation-expressions.fsx
dotnet fsi 04-type-inference-generics.fsx
dotnet fsi 05-functional-patterns.fsx
```

### History worth knowing

These five were originally written as `.fs` files and **never executed** — every
one of them failed to compile. They were converted to `.fsx` and fixed. The bugs
are instructive, so the fixes are commented in place rather than silently applied:

| File | Was broken by |
|:--|:--|
| `01` | a `result { }` builder that was never defined; a `sprintf` whose arguments were mis-indented inside a lambda; a local named `result` shadowing the builder |
| `02` | a return annotation of `(string * int list) list` on a function returning `(string * int) list`; a non-exhaustive tuple match (FS0025) that cannot be exhaustive because the method is a `string`; a record pattern with no type annotation; a JSON pretty-printer that indented continuation lines with the wrong padding |
| `03` | a parameter **named `task`**, which shadows the `task` builder and produces the baffling "FS0708: … builder defines a 'Return' method"; `Option.ofResult`, which does not exist; an `option { }` builder that was never defined; a fake timeout that awaited the task and caught a cancellation nothing ever raised |
| `04` | `minStr "zebra" "apple"` — applying a `string` as a function; a redefinition of the `(|>)` operator; helpers shadowing the prelude's `min`, `isNull` and `sizeof`; `let inline increment x = x + 1` presented as generic when the `1` literal pins it to `int` |
| `05` | redefinitions of `(>>)` and `(<<)`; `isOdd >> square` (composing a `bool` into arithmetic); the removed `!x` / `x := v` ref-cell operators; `Char.IsUpper` with no `open System`; an undefined `result { }` |

The lesson generalizes: **example code that has never been run is not an example,
it is a guess.** Every other `examples/` directory in this skill set is verified
the same way.

## Expert takeaways

1. **Domain-driven design**: Let types encode domain constraints; illegal states become unrepresentable.
2. **Exhaustive patterns**: Trust the compiler; pattern matching catches missing cases.
3. **Computation expressions**: Abstract monadic operations for async, error handling, and custom control flow.
4. **Type inference**: Let HM inference work; annotate at boundaries and for overload resolution.
5. **Immutability**: Build with pipelines and folds; avoid mutable state except in tight loops.
6. **Composition**: Functions and data transformations compose; build small, pure units and combine them.

## References

- [F# Language Guide](https://learn.microsoft.com/en-us/dotnet/fsharp/)
- [F# Style Guide](https://learn.microsoft.com/en-us/dotnet/fsharp/style-guide/)
- [Railway-Oriented Programming](https://fsharpforfunandprofit.com/rop/)
- [Computation Expressions](https://docs.microsoft.com/en-us/dotnet/fsharp/language-reference/computation-expressions)
