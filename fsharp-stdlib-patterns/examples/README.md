# fsharp-stdlib-patterns examples

Runnable `.fsx` scripts. **All three were executed against .NET SDK 8.0.428 / FSharp.Core 8.0.0.0** and their output verified.

```bash
dotnet fsi 01-recipes.fsx
dotnet fsi 02-error-handling.fsx
dotnet fsi 03-idioms-and-pitfalls.fsx     # emits FS0026 on purpose — that warning IS pitfall 10
```

| File | Covers |
|:--|:--|
| `01-recipes.fsx` | every recipe in [recipes.md](../references/recipes.md) on one dataset: counting/grouping (incl. `Map.change` folds and multi-level), top-N, duplicate-safe indexing, inner/left-outer joins, aggregation across a join, keyed diffing with `Set` algebra, running totals / deltas / moving averages / runs, chunking and a lazy paginated source via `unfold`, CSV and `key=value` parsing with `TryParse` active patterns, memoization (plain, recursive, `Lazy`), forest building from parent-pointer rows with DFS/BFS/flatten/depth, tuple-key and mixed-direction and decorate-sort-undecorate and natural sorting, date bucketing and ranges |
| `02-error-handling.fsx` | typed vs stringly-typed errors, `bind` short-circuiting for dependent steps, a `result { }` builder, applicative accumulation reporting **all three** validation errors at once, collect-then-partition, `sequence` vs `partition` over a list of `Result`, the exception boundary with specific catch types and no catch-all, `reraise` preserving the throw site, never swallowing cancellation, a private-constructor validated `Email` type, an `option { }` builder, and five anti-patterns beside their fixes |
| `03-idioms-and-pitfalls.fsx` | **idioms:** fused one-pass functions, partial application with subject-last ordering, `>>` vs `|>`, a `tap` for pipeline debugging, `||>`, the `fold`/`mapFold`/`scan`/`unfold` quartet, composing active patterns, escape-free local mutation. **pitfalls:** all 17 from [pitfalls.md](../references/pitfalls.md), each printing the surprising value |

## Findings these scripts established

- **`%A` is ~560× slower than typed specifiers.** 20 000 calls: `sprintf "%A"` **3368 ms**, `sprintf "%d %s"` **6.0 ms**, interpolation **14.2 ms**. This is the cheapest large win available in most F# logging code.
- **Two records sharing a field name break inference**, and FS0001 blames the *collection*, not the lambda. Hit while writing `01-recipes.fsx`: `Order` and `Customer` both had `CustomerId`, so `fun o -> o.CustomerId` resolved to the last-declared type (`Customer`). Annotate the parameter.
- **A lowercase name in a pattern binds rather than compares** — `| threshold ->` matched every input, and the next rule became unreachable (FS0026). `[<Literal>]` + a capitalized name fixes it.
- **`Seq.sortBy` buffers the whole source**: taking one element from `Seq.sortBy id src` touched all five source elements.
- **`Array.copy` is shallow** — mutating an element of the copy changed the original.
- **Decorate-sort-undecorate calls the key function once per element** (6 calls for 6 rows), not once per comparison.
- **`Map.ofList` on 3 pairs with a duplicate key yields 2 entries**, last one winning, with no diagnostic.
- Applicative `Result` reported **3 errors**; the `bind`-based builder on the same input reported **1**.

## Reading order

1. `03` idioms half — the habits that shape everything else.
2. `01` — recipes, once the vocabulary is familiar.
3. `02` — error handling, the part most codebases get wrong.
4. `03` pitfalls half — read before debugging anything surprising.
