# Collection performance

## The five mistakes that account for most slow F# collection code

1. **Indexing a list.** `List.item i` is O(n); inside a loop it is O(n²). Convert to an array once.
2. **`List.length` as a guard.** O(n) per call. Use `List.isEmpty` or pattern matching.
3. **Appending one element at a time.** `acc @ [x]` or `Array.append acc [|x|]` copies the accumulator every iteration → O(n²). Prepend-and-reverse, or use `ResizeArray`.
4. **Re-enumerating a `seq`.** Every pass re-runs every stage, including IO. Materialize once.
5. **Allocating intermediates between eager stages.** `Array.map |> Array.filter |> Array.map` builds three arrays; the `Seq` equivalent builds none.

```fsharp
// O(n^2)                                      // O(n)
xs |> List.fold (fun acc x -> acc @ [f x]) []  //  xs |> List.map f
let mutable a = [||]                           //  let acc = ResizeArray()
for x in xs do a <- Array.append a [|x|]       //  for x in xs do acc.Add x
                                               //  acc.ToArray()
```

## Complexity reference

| Operation | `list` | `array` | `seq` | `Map` | `Set` | `Dictionary` / `HashSet` | `ResizeArray` |
|:--|:--|:--|:--|:--|:--|:--|:--|
| index | O(n) | **O(1)** | O(n) | — | — | — | O(1) |
| head/first | O(1) | O(1) | O(1) | — | — | — | O(1) |
| last | O(n) | O(1) | O(n) | O(log n) | O(log n) | — | O(1) |
| prepend | **O(1)** | O(n) | O(1)† | — | — | — | O(n) |
| append one | O(n) | O(n) | O(1)† | — | — | — | **O(1)** amortized |
| length | O(n) | **O(1)** | O(n)‡ | O(1) | O(1) | O(1) | O(1) |
| lookup/contains | O(n) | O(n) | O(n) | O(log n) | O(log n) | **O(1)** | O(n) |
| insert/remove (persistent) | O(n) | O(n) | — | O(log n) | O(log n) | — | — |
| insert/remove (mutating) | — | — | — | — | — | O(1) | O(n) mid, O(1) end |
| sort | O(n log n) | O(n log n) | O(n log n)‡ | sorted already | sorted already | — | O(n log n) |
| structural equality | O(n) | O(n) | — | O(n) | O(n) | reference | reference |

† lazily — cost is paid at enumeration. ‡ buffers the entire sequence.

## Allocation characteristics

| Type | Per-element overhead | Locality |
|:--|:--|:--|
| `'T[]` | element only (+ one header) | **excellent** — contiguous |
| `ResizeArray<'T>` | element + slack (up to 2×) | excellent |
| `'T list` | one cons cell: header + value + tail pointer (~24–32 B on x64) | poor — pointer chasing |
| `'T seq` pipeline | one enumerator object per stage, plus per-`MoveNext` virtual dispatch | n/a |
| `Map`/`Set` | one tree node per element (header + key + value + 2 children + height) | poor |
| `'T option` | one allocation per `Some` (unless `voption`) | poor |

Implications:
- A million-element `int list` costs ~10× the memory of `int[]` and traverses far slower.
- `Map<int,int>` with a million entries is a million heap nodes; a `Dictionary` is a couple of arrays.
- `Seq` saves *intermediate collections* but spends *per-element dispatch*. It wins on large data with many stages, loses on small data.

## Fusion: when `Seq` pays

```fsharp
// Eager: 2 intermediate arrays, 3 passes
xs |> Array.map f |> Array.filter p |> Array.sum

// Lazy: 0 intermediates, 1 pass
xs |> Seq.map f |> Seq.filter p |> Seq.sum

// Fastest for hot numeric work: no abstraction at all
let mutable acc = 0.0
for i in 0 .. xs.Length - 1 do
    let y = f xs[i]
    if p y then acc <- acc + y
```

### Measured crossover: it is about STAGE COUNT, not size

Benchmarked on **.NET 10.0.15 / FSharp.Core 10.1** (`int[]`, `map`/`filter`/`sum`, total element-visits held constant at 2M):

| Array size | 1 stage (`sum`) | 2 stages (`map |> sum`) | 3 stages (`map |> filter |> sum`) |
|:--|:--|:--|:--|
| 10 | Array **2.9 ms** / Seq 7.9 ms | Array **7.9 ms** / Seq 60.7 ms | Array 95.2 ms / Seq **83.5 ms** |
| 50 | Array **2.1 ms** / Seq 5.1 ms | Array **5.1 ms** / Seq 29.8 ms | Array 81.1 ms / Seq **46.3 ms** |
| 1000 | Array **2.4 ms** / Seq 6.4 ms | Array **7.5 ms** / Seq 28.0 ms | Array 73.2 ms / Seq **43.8 ms** |

The pattern is the same at every size tested, and identical to what .NET 8 showed: **eager wins at 1–2 stages, `Seq` wins from 3 stages on.** The popular "`Seq` only pays off on big collections" rule is wrong — at 50 elements with three stages `Seq` was already ~1.8× faster, because `Array.filter`'s intermediate allocation costs more than three layers of `MoveNext` dispatch. Size mainly changes the *allocation* gap: at 1000 elements the 3-stage pipeline allocated 10.8 MB eagerly vs 0.6 MB lazily (~18×).

That the conclusion is stable across two runtime majors is the reason to trust it; the absolute milliseconds are not portable.

| Situation | Best choice |
|:--|:--|
| 1–2 stages, any size | eager `List`/`Array` |
| ≥ 3 stages, any size | `Seq` |
| allocation/GC pressure is the constraint | `Seq` (it allocates no intermediates) |
| numeric kernel, hot path | indexed `for` over `array` — beat both by ~10× above |
| unknown-size accumulation | `ResizeArray` → freeze |
| short-circuiting search | `Seq.tryFind`/`exists` (stops early) |

Reproduce with `examples/01-choosing-and-cost.fsx`; re-measure before acting on it, since JIT and FSharp.Core inlining both move these numbers (`[Core 11]` inlines collection callbacks, which favours the eager side).

## Short-circuiting

```fsharp
// Stops at the first match — cheap even on huge or infinite input
xs |> Seq.exists p
xs |> Seq.tryFind p
xs |> Seq.takeWhile p

// Forces everything — expensive
xs |> Seq.filter p |> Seq.isEmpty |> not      // use exists instead
xs |> Seq.length > 0                          // use isEmpty / tryHead
xs |> Seq.filter p |> Seq.length               // use sumBy (fun x -> if p x then 1 else 0)
```

`Array.exists`/`List.exists` short-circuit too; only `length`-style aggregates force.

## Struct-friendly choices

```fsharp
[<Struct>] type Point = { X: float; Y: float }      // no heap allocation per element
let points : Point[] = Array.zeroCreate n           // contiguous, cache-friendly

// voption avoids one allocation per Some in a hot loop
let tryFind (p: int -> bool) (xs: int[]) =
    let mutable result = ValueNone
    let mutable i = 0
    while result.IsNone && i < xs.Length do
        if p xs[i] then result <- ValueSome xs[i]
        i <- i + 1
    result
```

- `[<Struct>]` records/DUs inside an array give you a flat layout — the single biggest win for numeric data.
- `[<Struct>]` costs copying on every pass-by-value; keep structs small (≤ ~16–24 bytes) or pass `inref`.
- `[Core 9]` structural equality on struct types no longer boxes in `Array.contains`/`exists`/`tryFind`/`tryFindIndex` — a long-standing allocation bug, now fixed.
- `[Core 11]` struct DU cases with same-named same-typed fields share memory (a 7-case DU dropped 60 B → 16 B).

## `InlineIfLambda` and closure costs

```fsharp
// Without inlining, `folder` is a heap-allocated FSharpFunc invoked virtually per element
let inline foldItems ([<InlineIfLambda>] folder) state (items: 'T[]) =
    let mutable total = state
    for item in items do total <- folder total item
    total

// [Core 11] when the callback is opaque (not a literal lambda) but you still want
// the curried adaptation done once:
let inline foldItems2 ([<InlineIfLambda; OptimizeClosureIfNotInlined>] folder) state (items: 'T[]) =
    let mutable total = state
    for item in items do total <- folder total item
    total
```

`[Core 11]` selected `List`/`Array` functions already inline their callbacks internally, so plain `Array.map`/`fold` got faster without code changes.

## Parallelism

```fsharp
// CPU-bound, pure, substantial per-element work
let heavy = Array.Parallel.map expensive xs

// IO-bound: do NOT use Array.Parallel — bound async concurrency instead
let! results = urls |> Seq.map fetch |> Async.parallelLimit 8     // [Core 11]
let! results = Async.Parallel(urls |> Seq.map fetch, maxDegreeOfParallelism = 8)
```

`Array.Parallel.*` partitions over the thread pool. It helps only when per-element work is in the microseconds-or-more range; for trivial bodies the partitioning overhead dominates and it is slower than `Array.map`. The mapping function must be pure and thread-safe — a shared `Dictionary` or `ResizeArray` inside a parallel map is a data race.

## Benchmarking properly

```fsharp
// Quick and dirty, inside FSI
#time "on"
xs |> Array.map f |> Array.sum
#time "off"
```

`#time` reports real/CPU/GC counts and is fine for order-of-magnitude checks. For anything you will act on, use **BenchmarkDotNet** — it handles warm-up, JIT tiering, and GC noise that `#time` does not:

```fsharp
open BenchmarkDotNet.Attributes

type Bench() =
    let data = Array.init 10_000 id
    [<Benchmark(Baseline = true)>] member _.Eager() = data |> Array.map ((*) 2) |> Array.filter (fun x -> x % 3 = 0) |> Array.sum
    [<Benchmark>] member _.Lazy() = data |> Seq.map ((*) 2) |> Seq.filter (fun x -> x % 3 = 0) |> Seq.sum
```

Measure allocations (`[<MemoryDiagnoser>]`), not just time — in F# the allocation rate is usually what drives GC cost and tail latency.

## Checklist for a slow pipeline

1. Is a `seq` enumerated more than once? → materialize, or `Seq.cache`.
2. Is `List.length`, `List.item`, or `@` inside a loop? → change collection or algorithm.
3. Are there eager intermediates that `Seq` would fuse? → or conversely, is `Seq` overhead dominating small data? → flip the direction.
4. Is `Map`/`Set` on a hot lookup path? → `Dictionary`/`HashSet`, built once.
5. Is `Some`/tuple/boxed-struct allocation per element visible in GC stats? → `voption`, `[<Struct>]`, or restructure.
6. Is the per-element body heavy and pure? → `Array.Parallel`. Heavy and IO? → bounded async.
7. Still slow? → drop to an indexed `for` loop over an array, or `Span<'T>`.
