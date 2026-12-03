# fsharp-collections examples

Runnable `.fsx` scripts. **All four were executed against .NET SDK 10.0.404 / FSharp.Core 10.1.0.0 (runtime .NET 10.0.15)** — this repo's `global.json` pin — and their output verified. The numbers in `01` were measured on the machine that wrote this file; re-run them rather than trusting them.

```bash
dotnet fsi 01-choosing-and-cost.fsx     # ~15 s, allocates a few GB transiently
dotnet fsi 02-pipelines.fsx
dotnet fsi 03-laziness.fsx
dotnet fsi 04-map-set.fsx
```

| File | Covers |
|:--|:--|
| `01-choosing-and-cost.fsx` | measures every claim in [performance.md](../references/performance.md): list indexing vs array, `@`-append vs prepend vs `ResizeArray`, O(1) vs O(n) length, repeated `contains` vs a `Set`/`HashSet`, eager intermediates vs `Seq` fusion vs a raw loop, the stage-count crossover, short-circuiting, `Map` vs `Dictionary`, struct vs reference elements |
| `02-pipelines.fsx` | the naming system applied to a realistic record list: `choose` vs `filter`+`map`, `collect`, `fold`/`scan`/`reduce`/`foldBack`, `mapFold`, `groupBy`/`countBy`/`partition`/`partitionWith` `[Core 10]`, single- tuple- and custom-key sorting, sort stability, `windowed`/`pairwise`/`chunkBySize`/`splitInto`/`splitAt`, `zip`/`unzip`/`allPairs`/`transpose`, throwing vs `try*`, the missing `Seq` functions, `distinct` vs `Set`, `unfold` |
| `03-laziness.fsx` | what runs when, stage fusion traced element-by-element, double enumeration measured with a counter, `Seq.cache` incremental memoization, mutable-source visibility, mutate-during-enumerate, a lazy/eager probe over 10 functions, infinite sequences, `take` failing late vs `truncate`, `seq { }` features, `use` disposal per enumeration, `Seq.readonly` |
| `04-map-set.fsx` | `Map.change` for insert/update/delete in one traversal, the `Map.ofList` duplicate-key data loss, hand-rolled `union`/`mergeWith`/`choose`/`mapKeys`, key ordering and range scans, `find` vs `tryFind`, full set algebra with operators, `Set.map` shrinking, routing missing `Set` functions through `Seq`, structural equality vs `Dictionary`, `dict` throwing, build-mutable/return-immutable, `comparison` vs `equality` constraints |

## Findings these scripts established

Each of these was measured or observed, not assumed:

- **`Array.sum`/`List.sum`/`Seq.sum` use checked arithmetic** — `[Int32.MaxValue; 1] |> List.sum` throws `OverflowException`, while `Int32.MaxValue + 1` wraps silently. Aggregate with `sumBy int64`.
- **The eager/lazy crossover is about stage count, not size.** Eager wins at 1–2 stages by 3–8×; `Seq` wins from 3 stages on — already at 50 elements. The usual "`Seq` is for big collections" advice is wrong. **This held identically on .NET 8 and .NET 10**, which is why it is worth trusting.
- **An indexed `for` loop beat both pipeline styles by ~9×** on a 2M-element numeric reduction (5.5 ms vs 48–50 ms).
- **`acc @ [x]` in a 20 000-iteration loop cost 3119 ms and 6.25 GB of allocation**; prepend-then-reverse cost 3.4 ms and 1.2 MB.
- **`List.item` in a loop over 20 000 elements: 307 ms vs 0.0 ms** for array indexing.
- **`List.length` × 100 on a 200 000-element list: 187 ms vs 1.8 ms** for `Array.length`.
- **`Map` vs `Dictionary` for 200 000 inserts + lookups: 238 ms / 178 MB vs 11 ms / 12 MB.**
- **Struct records roughly halved both time and allocation** for a 1M-element array (24.7 → 13.7 ms, 39 → 15 MB).
- **`partitionWith` is `[Core 10]`** and lives on `List`/`Array`/`Set`/`Array.Parallel` but **not** `Seq` or `Map` — it splits *and* transforms with a different type per side.
- **`Seq.take n` does not throw when called** — only when enumerated, so the exception surfaces far from the cause. `Seq.truncate` is tolerant.
- **`dict` throws `NotSupportedException`** on `Add`, despite its `IDictionary` type.
- **`Map`/`Set` keys require `comparison`**; `Dictionary` only requires `equality`.
- **`Seq.isEmpty` pulls exactly one element**; `Seq.sortBy` and `Seq.groupBy` buffer everything despite returning a `seq`.

## Reading order

1. `02` — the vocabulary, on data that looks like real work.
2. `03` — laziness, because it is where correctness goes wrong.
3. `04` — keyed collections and the duplicate-key trap.
4. `01` — the costs, once you know what the operations are.
