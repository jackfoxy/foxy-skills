# F# Examples

Practical examples demonstrating expert-level F# patterns and techniques.

## 01-domain-modeling.fs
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

## 02-pattern-matching.fs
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

## 03-computation-expressions.fs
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

## 04-type-inference-generics.fs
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

## 05-functional-patterns.fs
**Topic**: Pipelines, composition, immutability, and pure functions

- Build functional pipelines with `|>`
- Function composition with custom operators
- Partial application to create specialized functions
- Immutability and non-destructive updates
- Fold patterns for aggregation and transformation
- Monadic composition with Result for validation
- Lazy evaluation with `lazy` and infinite sequences
- Railway-oriented programming (success/failure tracks)
- Applicative and functor patterns

**Key Patterns**:
- Pipelines as readable data transformations
- Composition for reusable, testable functions
- Fold for functional accumulation
- Validation chains with Result
- Two-track (railway) model for error handling
- Lazy sequences for memory efficiency

## Running the Examples

Each file is a standalone F# module with a `demo ()` function. To run:

```bash
dotnet fsi 01-domain-modeling.fs
# or
dotnet fsi 02-pattern-matching.fs
# etc.
```

Or incorporate into a project:

```fsharp
#load "01-domain-modeling.fs"
demo ()
```

## Expert Takeaways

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
