# `Array` — contiguous, mutable, fixed-length

```fsharp
let xs = [| 1; 2; 3 |]
let ys : int[] = Array.zeroCreate 100
```

O(1) indexing, cache-friendly, the .NET interop currency, and **mutable** — the only FSharp.Core collection where in-place algorithms are idiomatic. **135 public functions** on FSharp.Core 10.1 (verified by reflection; 134 on Core 8 — `partitionWith` was added) — the largest module.

## Full surface

**Construct** `empty`, `singleton`, `create`, `zeroCreate`, `init`, `replicate`, `unfold`, `ofList`, `ofSeq`
**Inspect** `isEmpty`, `length`, `head`, `tryHead`, `last`, `tryLast`, `tail`, `item`, `tryItem`, `get`, `exactlyOne`, `tryExactlyOne`, `indexed`
**Mutate in place** `set`, `fill`, `copy`, `copyTo`, `blit`, `sortInPlace`, `sortInPlaceBy`, `sortInPlaceWith`, `reverse`(returns new; use `Array.Reverse` for in-place), `randomShuffleInPlace`(+`With`/`By`)
**Transform** `map`, `mapi`, `map2`, `mapi2`, `map3`, `mapFold`, `mapFoldBack`, `collect`, `choose`, `filter`, `where`, `rev`, `permute`, `transpose`, `sub`, `getSubArray`
**Aggregate** `fold`, `fold2`, `foldBack`, `foldBack2`, `reduce`, `reduceBack`, `scan`, `scanBack`, `sum`, `sumBy`, `average`, `averageBy`, `max`, `maxBy`, `min`, `minBy`, `countBy`
**Search** `exists`, `exists2`, `forall`, `forall2`, `contains`, `find`, `findBack`, `tryFind`, `tryFindBack`, `findIndex`, `findIndexBack`, `tryFindIndex`, `tryFindIndexBack`, `pick`, `tryPick`
**Structure** `append`, `concat`, `partition`, `partitionWith` `[Core 10]`, `groupBy`, `splitAt`, `splitInto`, `chunkBySize`, `windowed`, `pairwise`, `insertAt`, `insertManyAt`, `removeAt`, `removeManyAt`, `updateAt`
**Order** `sort`, `sortBy`, `sortWith`, `sortDescending`, `sortByDescending`, `compareWith`
**Dedupe** `distinct`, `distinctBy`, `except`
**Pair** `zip`, `zip3`, `unzip`, `unzip3`, `allPairs`
**Slice** `take`, `takeWhile`, `skip`, `skipWhile`, `truncate`
**Effect** `iter`, `iteri`, `iter2`, `iteri2`
**Convert** `toList`, `toSeq`
**Random** `randomShuffle`(+`With`/`By`/`InPlace`/`InPlaceWith`/`InPlaceBy`), `randomChoice`(+`With`/`By`), `randomChoices`(+`With`/`By`), `randomSample`(+`With`/`By`)

Array-only vs `List`: `create`, `zeroCreate`, `set`, `fill`, `copy`, `copyTo`, `sub`/`getSubArray`, `sortInPlace*`, `randomShuffleInPlace*`.

## Indexing and slicing

```fsharp
xs[0]                 // F# 6+ bracket syntax (no dot)
xs.[0]                // older, still valid
xs[0] <- 99           // mutate
xs[1..3]              // slice (inclusive both ends) — allocates a copy
xs[..2]               // from start
xs[2..]               // to end
xs[*]                 // whole array copy

Array.sub xs 1 3      // same as xs[1..3], explicit start+count
Array.blit src 0 dst 0 n   // fast block copy, no allocation
```

Slices **allocate**. In a hot loop use indices, `Array.blit`, or `Span<'T>`.

## In-place vs copying

Every `sort*` has two forms. Choose deliberately:

```fsharp
let sorted = Array.sortBy f xs      // returns a NEW array, xs untouched
Array.sortInPlaceBy f xs            // mutates xs, returns unit

// Reverse
let r = Array.rev xs                // new array
System.Array.Reverse xs             // in place (BCL)

// Shuffle
let s = Array.randomShuffle xs      // new array
Array.randomShuffleInPlace xs       // in place
```

`sortInPlace*` is the right default for a locally-owned array; returning a sorted copy of a caller's array and also mutating it is the classic bug. **F# sorts are stable** for the copying forms (`sort`, `sortBy`, `sortWith`); `sortInPlace*` uses `Array.Sort` and is **not** stable. If equal-key order matters, use the copying form.

## Numeric and performance idioms

```fsharp
// Prefer a for-loop over pipelines on hot numeric paths
let dot (a: float[]) (b: float[]) =
    let mutable acc = 0.0
    for i in 0 .. a.Length - 1 do
        acc <- acc + a[i] * b[i]
    acc

// Pre-allocate instead of growing
let squares n =
    let out = Array.zeroCreate n
    for i in 0 .. n - 1 do out[i] <- i * i
    out

// Array.init is as fast and clearer when the body is pure
let squares' n = Array.init n (fun i -> i * i)

// Fuse stages through seq to avoid intermediate arrays
let result =
    xs |> Seq.filter p |> Seq.map f |> Seq.sum       // one pass, no temp arrays
// vs: xs |> Array.filter p |> Array.map f |> Array.sum  (two temp arrays)
```

`Array.length` is O(1) (`xs.Length`), so array loops are cheap in a way list loops are not.

## `Array.Parallel`

39 functions (verified on Core 10.1; 38 on Core 8): `init`, `map`, `mapi`, `iter`, `iteri`, `choose`, `collect`, `filter`, `partition`, `partitionWith` `[Core 10]`, `groupBy`, `exists`, `forall`, `tryFind`, `tryFindIndex`, `tryPick`, `reduce`, `reduceBy`, `sum`, `sumBy`, `average`, `averageBy`, `max`, `maxBy`, `min`, `minBy`, `sort`, `sortBy`, `sortDescending`, `sortByDescending`, `sortWith`, `sortInPlace`, `sortInPlaceBy`, `sortInPlaceWith`, `zip`.

```fsharp
let heavy = Array.Parallel.map expensiveTransform xs
```

Worth it only when the per-element work clearly exceeds scheduling overhead (rule of thumb: microseconds, not nanoseconds, per element) and the function is pure and thread-safe. Otherwise it is slower than `Array.map`. For IO-bound work use `Async`/`Task` with a concurrency limit instead — see [fsharp-stdlib/references/async-task.md](../../fsharp-stdlib/references/async-task.md).

## Multidimensional and jagged

```fsharp
// Rectangular: 'T[,]
let grid = Array2D.init 3 4 (fun r c -> r * 4 + c)
grid[1, 2]
grid[1, 2] <- 99
Array2D.length1 grid      // rows
Array2D.length2 grid      // cols
Array2D.map ((*) 2) grid
grid[1, *]                // a row slice -> 'T[]
grid[*, 2]                // a column slice -> 'T[]
array2D [ [1; 2]; [3; 4] ]   // from nested lists

// Jagged: 'T[][] — rows may differ in length, full Array module applies
let jagged = [| [| 1 |]; [| 2; 3 |] |]
jagged |> Array.map Array.sum
```

`Array2D` is deliberately small — **19 functions** (verified): `create`, `createBased`, `zeroCreate`, `zeroCreateBased`, `init`, `initBased`, `copy`, `copyTo`, `get`, `set`, `iter`, `iteri`, `map`, `mapi`, `length1`, `length2`, `base1`, `base2`, `rebase`. There is **no** `Array2D.fold`, `filter`, `exists`, `sum`, or `toSeq` — flatten with `Seq.cast<'T> grid` or loop. `Array3D`/`Array4D` are smaller still.

`[Core 11]`: `Array2D.create`/`init`/`rebase` use the zero-based allocation path and `map`/`mapi`/`copy` can use a newer allocation API — relevant for Native AOT.

```fsharp
// Flatten a 2D array
grid |> Seq.cast<int> |> Seq.sum
```

## `ResizeArray<'T>` (= `System.Collections.Generic.List<T>`)

```fsharp
let acc = ResizeArray()
for x in source do
    if p x then acc.Add (f x)
let frozen = acc.ToArray()           // freeze at the boundary
```

The right tool for "accumulate an unknown number of items in a loop". Amortized O(1) `Add`. Use `ResizeArray(capacity)` when the size is roughly known. Never let one escape as part of a public immutable-looking API; convert to `'T[]` or `'T list` first.

## `Span<'T>` / `Memory<'T>`

```fsharp
let sumSpan (span: System.ReadOnlySpan<int>) =
    let mutable total = 0
    for i in 0 .. span.Length - 1 do total <- total + span[i]
    total

sumSpan (System.ReadOnlySpan xs)
sumSpan (xs.AsSpan(1, 2))            // zero-copy slice
```

Zero-allocation slicing for parsing and numeric kernels. Restriction: a `Span` **cannot cross an `async`/`task` suspension point** and cannot be captured in a closure — use `Memory<'T>` there and `.Span` inside the synchronous part.

## Throwing vs `try`

Same rules as `List` — `head`/`last`/`find`/`item`/`max`/`average`/`exactlyOne` throw on empty or missing; `tryHead`/`tryLast`/`tryFind`/`tryItem`/`tryExactlyOne` return `option`; `take`/`skip` throw on short input while `truncate` tolerates it. Plus array-specific:

```fsharp
xs[99]                          // IndexOutOfRangeException
Array.get xs 99                 // IndexOutOfRangeException
Array.tryItem 99 xs             // None
Array.zeroCreate -1             // ArgumentException
Array.sub xs 0 99               // ArgumentException
```

## Equality and copying semantics

```fsharp
[| 1; 2 |] = [| 1; 2 |]         // true — F# gives arrays STRUCTURAL equality
System.Object.ReferenceEquals([|1|], [|1|])    // false
let shallow = Array.copy xs      // shallow! element references are shared
```

Structural array equality is an F#-only behaviour (C# compares references) — convenient in tests, surprising when an array is used as a mutable cache key. `Array.copy` is shallow; for an array of mutable records you must deep-copy yourself.

`[Core 11]`: empty results may be a **shared** empty array instance — never rely on reference identity of empty arrays.

## When `array` is the wrong choice

- You need persistence/structural sharing across versions → `list` or `Map`/`Set`.
- You pattern-match head/tail recursively → `list` (array patterns exist but are clumsy).
- The data is unbounded or IO-streamed → `seq`.
- You are appending one element at a time → `ResizeArray` (each `Array.append` copies everything).
