# Performance techniques

Complexity tables and measured pipeline benchmarks live in [fsharp-collections/references/performance.md](../../fsharp-collections/references/performance.md). This file is about the *techniques*.

## Order of operations

1. **Measure.** `#time "on"` in FSI for orders of magnitude; BenchmarkDotNet with `[<MemoryDiagnoser>]` for anything you will act on. All numbers below are **.NET 10.0.15 / FSharp.Core 10.1**.
2. **Fix the algorithm.** An O(n²) `@`-append or `List.item` loop dwarfs every micro-optimization. (Measured: 3119 ms → 3.4 ms by switching to prepend-then-reverse.)
3. **Fix the data structure.** `Map` → `Dictionary` on a hot lookup path was 238 ms / 178 MB → 11 ms / 12 MB for 200 k operations.
4. **Fix the allocation.** Fuse stages, use `[<Struct>]`/`voption`, pre-size collections.
5. **Then** inline, loop, or parallelize.

In F# the allocation rate usually drives the cost — watch GC bytes, not just milliseconds.

## Allocation reduction

```fsharp
// Pre-size when the count is known or estimable
let acc = ResizeArray(expectedCount)
let out = Array.zeroCreate n

// Fuse stages so no intermediate collection is built
xs |> Seq.map f |> Seq.filter p |> Seq.sum          // 0.6 MB
xs |> Array.map f |> Array.filter p |> Array.sum    // 10.8 MB for the same 1000-element input

// choose instead of map |> filter |> map
xs |> List.choose (fun x -> if p x then Some (f x) else None)

// sumBy instead of map |> sum
xs |> List.sumBy f

// tryPick instead of tryFind |> Option.map
xs |> List.tryPick (fun x -> if p x then Some (f x) else None)

// Map.change instead of tryFind + add
m |> Map.change k (function Some v -> Some (v + 1) | None -> Some 1)

// Avoid an Option allocation per element in hot loops
let mutable found = ValueNone
```

## Structs

```fsharp
[<Struct>] type Point = { X: float; Y: float }
[<Struct>] type Result2 = Hit of distance: float | Miss

let points : Point[] = Array.zeroCreate 1_000_000   // flat, contiguous
```

Measured: a struct record array of 1M elements roughly halved both time (24.7 → 13.7 ms) and allocation (39 MB → 15 MB) versus a reference record.

Rules: keep structs small (≤ ~16–24 bytes); they are copied on every pass. Use `inref`/`byref` for larger ones. Don't make a struct of something you pattern-match heavily across module boundaries — the copies add up.

`[Core 9]` struct equality no longer boxes in `Array.contains`/`exists`/`tryFind`/`tryFindIndex` — a 9-year-old allocation bug, now fixed (`ArrayContainsNonexisting`: 5190 ns / 24 kB → 766 ns / 0 B).

`[Core 11]` struct DU cases with identically-named, identically-typed fields share memory (`sizeof` dropped from 60 to 16 bytes on a 7-case example).

## Inlining and closures

```fsharp
// Every call allocates an FSharpFunc for the lambda and dispatches virtually per element
let fold folder state (items: 'T[]) =
    let mutable acc = state
    for x in items do acc <- folder acc x
    acc

// InlineIfLambda eliminates both when the caller passes a literal lambda
let inline fold ([<InlineIfLambda>] folder) state (items: 'T[]) =
    let mutable acc = state
    for x in items do acc <- folder acc x
    acc

// [Core 11] when the callback is NOT a literal lambda, adapt the curried form once
let inline fold2 ([<InlineIfLambda; OptimizeClosureIfNotInlined>] folder) state (items: 'T[]) =
    let mutable acc = state
    for x in items do acc <- folder acc x
    acc
```

`[Core 11]` inlines callbacks inside selected `List`/`Array` functions, so plain `Array.map`/`fold` got faster with no code change — which shifts the eager-vs-`Seq` crossover back toward eager. Re-measure after upgrading.

Costs of `inline`: larger IL, slower compilation, and the function's constraints leak into inferred signatures. Inline leaf helpers, not whole modules.

## Caching and memoization

```fsharp
// Single expensive value: Lazy is memoized and thread-safe
let schema = lazy (loadSchema ())

// Pure function of a hashable key
let memoize f =
    let cache = System.Collections.Generic.Dictionary<_, _>()
    fun x ->
        match cache.TryGetValue x with
        | true, v -> v
        | _ -> let v = f x in cache[x] <- v; v

// Thread-safe
let memoizeSafe f =
    let cache = System.Collections.Concurrent.ConcurrentDictionary<_, _>()
    fun x -> cache.GetOrAdd(x, System.Func<_,_>(f))

// Hoist loop-invariant work out of the lambda — the most common missed win
let regex = System.Text.RegularExpressions.Regex pattern   // compile ONCE
xs |> List.filter regex.IsMatch
// not: xs |> List.filter (fun x -> Regex.IsMatch(x, pattern))   // recompiles per element
```

An unbounded memo cache is a memory leak in a long-lived process. Use `MemoryCache`, a size-capped LRU, or scope the cache to the request.

## Hoisting and precomputation

```fsharp
// Repeated membership: build the set once
let allowed = Set.ofList allowedList                  // or HashSet for speed
xs |> List.filter allowed.Contains
// Measured on .NET 10: 32.4 ms (List.contains per item) -> 9.3 ms (Set) -> 2.8 ms (HashSet)

// Decorate-sort-undecorate when the sort key is expensive
rows |> List.map (fun r -> expensiveKey r, r) |> List.sortBy fst |> List.map snd

// Comparer reuse
let cmp = LanguagePrimitives.FastGenericComparer<MyKey>
```

## Strings

```fsharp
open System.Text

// Loop concatenation is O(n²) in allocation
let bad xs = xs |> List.fold (fun acc x -> acc + string x) ""

// Join a sequence
let good xs = xs |> List.map string |> String.concat ""

// Build incrementally
let sb = StringBuilder(estimatedCapacity)
for x in xs do sb.Append(x).Append(',') |> ignore
sb.ToString()

// Avoid sprintf "%A" in logs — reflection-based and ~220x slower than %d/%s.
// Measured, 20k calls on .NET 10:
//   "%A"          2927 ms / 486 MB
//   "%d %s"         13.4 ms / 4.5 MB
//   interpolation    6.5 ms / 1.1 MB   <- cheapest on .NET 10
printfn "%A" bigRecord            // slow
printfn "%s" (describe bigRecord) // fast
printn (describe bigRecord)       // [Core 11], no format layer

// Zero-allocation parsing with spans
let parseCsvFirstField (line: string) =
    let span = line.AsSpan()
    let i = span.IndexOf ','
    if i < 0 then span else span.Slice(0, i)
```

`sprintf` walks its format at runtime; interpolation often compiles to `String.Concat`. In hot paths prefer interpolation or explicit concatenation — on .NET 10 interpolation measured ~2× faster than even `sprintf "%d %s"`.

## Parallelism

```fsharp
// CPU-bound, pure, substantial per-element work (microseconds+)
let result = Array.Parallel.map expensive xs

// IO-bound: bound the concurrency, never Array.Parallel
let! results = Async.Parallel(urls |> Seq.map fetch, maxDegreeOfParallelism = 8)
let! results = urls |> Seq.map fetch |> Async.parallelLimit 8          // [Core 11] only
let! results = factories |> Task.parallelLimit 8 ct                    // [Core 11] only

// Partition work manually for large reductions
let parallelSum (xs: float[]) =
    let chunks = xs.Length / System.Environment.ProcessorCount + 1
    xs
    |> Array.chunkBySize chunks
    |> Array.Parallel.map Array.sum
    |> Array.sum
```

`Array.Parallel` is slower than `Array.map` for trivial bodies — partitioning overhead dominates. The mapped function must be pure and thread-safe; a shared `Dictionary` or `ResizeArray` inside it is a data race (use `ConcurrentDictionary`, or per-partition accumulators merged at the end).

## Tail calls and stack safety

```fsharp
// Not tail-recursive — stack overflow around 10^5–10^6
let rec sum = function [] -> 0 | h :: t -> h + sum t

// Tail-recursive with an accumulator
let sum xs =
    let rec go acc = function [] -> acc | h :: t -> go (acc + h) t
    go 0 xs

// Or just fold
let sum xs = List.fold (+) 0 xs

// [<TailCall>] makes the compiler verify your intent (F# 8+)
[<TailCall>]
let rec go acc = function [] -> acc | h :: t -> go (acc + h) t
```

`List.foldBack` and `Array.foldBack` are implemented without deep recursion, so they are safe where a hand-rolled right fold is not. For deep trees prefer an explicit `Stack`/`Queue` over recursion.

## Measuring

```fsharp
// FSI: orders of magnitude only
#time "on"
expensiveThing ()
#time "off"

// In-script, with allocation
let bench label f =
    System.GC.Collect()
    let before = System.GC.GetTotalAllocatedBytes true
    let sw = System.Diagnostics.Stopwatch.StartNew()
    let r = f ()
    sw.Stop()
    printfn "%-30s %7.1f ms %8d KB" label sw.Elapsed.TotalMilliseconds
        ((System.GC.GetTotalAllocatedBytes true - before) / 1024L)
    r
```

For decisions, use BenchmarkDotNet — it handles warm-up, tiered JIT, and GC noise that ad-hoc timing does not. Always report allocations alongside time.

## What not to bother with

- Replacing `|>` with direct calls — the compiler erases pipes.
- `List` → `Array` conversion for a single traversal — the conversion costs more than it saves.
- `inline` on everything — compile time and IL size grow for no measurable gain.
- `Array.Parallel` on small arrays or trivial bodies — usually a regression.
- `voption`/`[<Struct>]` without a measurement — they cost clarity and can cost copies.
- Hand-rolled loops where a library function is already O(n) and not in a hot path.
