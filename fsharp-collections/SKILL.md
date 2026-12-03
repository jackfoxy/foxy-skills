---
name: fsharp-collections
description: Reference for F# collections — List, Array, Seq, Map, Set, plus ResizeArray, dict/Dictionary, Array2D and the .NET immutable collections. Covers how to choose between them, complexity and allocation characteristics, the cross-module function naming system, laziness pitfalls, and performance techniques. Use when picking a collection type, looking up a List/Array/Seq/Map/Set function, or fixing a slow or wrongly-lazy collection pipeline.
user-invocable: true
disable-model-invocation: false
---

# fsharp-collections

FSharp.Core ships five collection modules that share one naming system. Learn the system once and you know ~400 functions. Companion skills: [fsharp-stdlib](../fsharp-stdlib/SKILL.md) (the rest of FSharp.Core), [fsharp-stdlib-patterns](../fsharp-stdlib-patterns/SKILL.md) (recipes and pitfalls), [fsharp-coding](../fsharp-coding/SKILL.md) (the language).

**Authority:** the [FSharp.Core API docs](https://fsharp.github.io/fsharp-core-docs/) win. Version-gated APIs are marked `[Core N]`; reflect over the assembly when it matters (see [fsharp-stdlib/references/versions.md](../fsharp-stdlib/references/versions.md)).

## Choose the collection first

| Type | Representation | Pick it when | Avoid when |
|:--|:--|:--|:--|
| `'T list` | immutable singly-linked | you prepend/`::`, pattern-match head/tail, recurse, and sizes are modest | you index, append repeatedly, or hold millions of elements |
| `'T[]` | contiguous, **mutable**, fixed length | you index, do numeric work, need throughput/locality, or interop with .NET | you need persistence or structural sharing |
| `'T seq` (`IEnumerable<'T>`) | lazy pull-stream | input is huge/infinite/IO-backed, or you want to fuse stages without intermediates | you enumerate more than once, or need a count/index |
| `Map<'K,'V>` | immutable balanced tree | keyed lookup **with** persistence, ordered iteration, structural equality | hot-path lookups where a hash table wins |
| `Set<'T>` | immutable balanced tree | membership/union/intersect with persistence, ordered iteration | hot-path membership (use `HashSet`) |
| `ResizeArray<'T>` (`List<T>`) | growable array | local accumulation in a loop before freezing | anything escaping the function as mutable |
| `IDictionary` via `dict` | immutable **view** over a hash table | fast read-only keyed lookup, no ordering needed | you need `Map`'s persistence or equality |
| `Dictionary<'K,'V>` / `HashSet<'T>` | hash table | maximum lookup throughput, local or encapsulated | shared mutable state, structural equality |
| `Array2D` / `'T[,]` | rectangular grid | matrices, grids, image data | jagged data (use `'T[][]`) |
| `System.Collections.Immutable` | persistent hash/array | you need persistence *and* hashing, or .NET-ecosystem interop | F#-idiomatic code where `Map`/`Set` suffice (they have structural equality; Immutable* do not) |

Rule of thumb: **`list` for shapes you match on, `array` for data you compute over, `seq` for pipelines you stream, `Map`/`Set` for keyed/persistent, hash tables when a profiler says so.**

## Complexity at a glance

| Operation | `list` | `array` | `seq` | `Map` | `Set` | `Dictionary` |
|:--|:--|:--|:--|:--|:--|:--|
| head / first | O(1) | O(1) | O(1) | — | — | — |
| index `[i]` | **O(n)** | O(1) | O(n) | — | — | — |
| prepend | O(1) | O(n) | O(1) lazily | — | — | — |
| append one | **O(n)** | O(n) | O(1) lazily | — | — | — |
| append two (`@`) | O(left) | O(n+m) | O(1) lazily | — | — | — |
| length | O(n) | **O(1)** | **O(n)** (and forces) | O(1) | O(1) | O(1) |
| lookup by key | — | — | — | O(log n) | O(log n) | **O(1)** |
| add/remove (persistent) | — | — | — | O(log n) | O(log n) | O(1) *mutating* |
| contains | O(n) | O(n) | O(n) | O(log n) | O(log n) | O(1) |
| iterate | O(n) | O(n) | O(n) | O(n) ordered | O(n) ordered | O(n) unordered |

The two that cause most real bugs: **`List.length` is O(n)** (never use it as a loop bound or in a predicate) and **`Seq.length` forces the whole sequence** (and re-runs its side effects).

## The naming system

Learn these stems and the prefix/suffix rules compose them:

| Stem | Meaning |
|:--|:--|
`map` `mapi` `map2` `mapFold` | transform (with index / two inputs / threading state) |
`iter` `iteri` `iter2` | effect, returns `unit` |
`filter` `where` | keep matching |
`choose` | map **and** filter via `'T -> 'U option` |
`collect` | map to collections and flatten |
`fold` `foldBack` `reduce` `reduceBack` `scan` `scanBack` | accumulate (scan keeps intermediates) |
`exists` `forall` `contains` | predicates |
`find` `findIndex` `pick` `item` `head` `last` `exactlyOne` | retrieve — **throw** when absent |
`tryFind` `tryFindIndex` `tryPick` `tryItem` `tryHead` `tryLast` `tryExactlyOne` | retrieve — return `option` |
`sort` `sortBy` `sortWith` `sortDescending` `sortByDescending` | ordering |
`groupBy` `countBy` `partition` `splitInto` `chunkBySize` `windowed` `pairwise` | structuring |
`distinct` `distinctBy` `except` `unique` | deduplication |
`zip` `zip3` `unzip` `unzip3` `allPairs` `transpose` | pairing |
`take` `skip` `truncate` `takeWhile` `skipWhile` | slicing — `take`/`skip` **throw** if too short, `truncate` does not |
`append` `concat` `insertAt` `removeAt` `updateAt` | structural edits |
`ofList` `ofArray` `ofSeq` `toList` `toArray` `toSeq` | conversions |
`sum` `sumBy` `average` `averageBy` `max` `maxBy` `min` `minBy` | aggregates |
`init` `create` `replicate` `empty` `singleton` `zeroCreate` `unfold` | construction |
`randomShuffle` `randomChoice` `randomChoices` `randomSample` `[Core 9]` | sampling (+ `…With`/`…By` variants) |

Three invariants that hold throughout:
1. **Function first, collection last** — everything pipes.
2. **`try`-prefix returns `option`; the bare name throws.** Prefer `try*` in library code.
3. **`…Back` reverses direction; `…By` projects a key; `…i` supplies an index; `…2`/`…3` take multiple inputs.**

Suffix/prefix absences are informative: there is no `Seq.sortInPlace` (laziness), no `List.set` (immutability), no `Map.tryItem` (keys aren't indices).

## Workflow

**Choosing:** work from the access pattern, not habit. Indexing or numeric throughput → `array`. Head/tail recursion or pattern matching → `list`. Streaming or possibly-infinite → `seq`. Keyed → `Map` (persistent) or `Dictionary` (fast). Then confirm against the complexity table.

**Converting:** convert **once**, at the edge. `|> List.ofSeq` in the middle of a pipeline usually means the wrong starting type. A `Seq` pipeline that ends in `Array.ofSeq` is fine; one that round-trips `toList`/`ofList` between stages is a defect.

**Fixing a slow pipeline:** check in this order — (1) is a `seq` being enumerated more than once? (2) is `List.length`/`List.item`/`@` inside a loop? (3) are there intermediate `list`/`array` allocations that `seq` would fuse away? (4) is `Map` being used where a `Dictionary` belongs? (5) only then micro-optimize. See [references/performance.md](references/performance.md).

**Fixing wrong results:** suspect laziness (`Seq` captured before a mutation), `Map.ofList` duplicate-key silent-last-wins, sort stability assumptions, structural equality on `NaN`, or `distinct` on a type with custom equality.

## Reference map

| Topic | File |
|:--|:--|
| `List` — full surface, cons/pattern-matching idioms, recursion, when O(n) bites | [references/list.md](references/list.md) |
| `Array` — full surface, in-place operations, slicing, `Array2D`/jagged, `Array.Parallel`, `Span` | [references/array.md](references/array.md) |
| `Seq` — laziness semantics, `cache`, `unfold`, `delay`, re-enumeration hazards, infinite sequences | [references/seq.md](references/seq.md) |
| `Map` and `Set` — full surface, ordering, `change`, set algebra, vs `Dictionary`/`HashSet`/`dict` | [references/map-set.md](references/map-set.md) |
| Which functions exist in which module — the cross-module availability table | [references/cross-module.md](references/cross-module.md) |
| Complexity, allocation, fusion, structs, parallelism, benchmarking | [references/performance.md](references/performance.md) |

Runnable, verified examples: [examples/](examples/) — see [examples/README.md](examples/README.md).
