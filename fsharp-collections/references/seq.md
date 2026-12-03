# `Seq` — lazy pull-based sequences

```fsharp
type 'T seq = System.Collections.Generic.IEnumerable<'T>
```

`Seq` is not a data structure — it is a **recipe for producing elements on demand**. Every `list`, `array`, `Map`, `Set`, `string`, and .NET collection is already a `seq`, so `Seq` functions work on all of them. **122 public functions** on FSharp.Core 10.1 (verified by reflection; unchanged from Core 8 — `Seq` did *not* gain `partitionWith`).

## Laziness is the whole story

```fsharp
let xs =
    seq {
        printfn "producing 1"; yield 1
        printfn "producing 2"; yield 2
    }

// Nothing printed yet.
let mapped = xs |> Seq.map (fun x -> printfn "mapping %d" x; x * 10)
// Still nothing printed.
mapped |> Seq.toList    // NOW it runs, interleaved: producing 1 / mapping 1 / producing 2 / mapping 2
mapped |> Seq.toList    // Runs the WHOLE THING AGAIN — side effects repeat
```

Consequences you must internalize:

1. **Building a `seq` runs no code.** A pipeline of ten `Seq` stages allocates ten thin wrappers and does nothing.
2. **Enumerating twice runs everything twice** — including IO, randomness, and mutation.
3. **Elements are produced one at a time and flow through all stages** before the next element starts. That is why `Seq` fuses stages and avoids intermediate collections.
4. **A `seq` over a mutable source sees later mutations.** Capturing `seq { for x in resizeArray -> x }` and then mutating the `ResizeArray` changes the sequence (or throws `InvalidOperationException`).

```fsharp
// The classic bug
let acc = ResizeArray [1; 2; 3]
let view = acc |> Seq.map ((*) 2)
acc.Add 4
view |> Seq.toList          // [2; 4; 6; 8]  — 4 appeared after the fact
```

Fix by materializing at the boundary (`List.ofSeq`/`Array.ofSeq`) or by `Seq.cache`.

## Full surface

**Construct** `empty`, `singleton`, `init`, `initInfinite`, `replicate`, `unfold`, `delay`, `ofList`, `ofArray`, `cast`
**Control laziness** `cache`, `readonly`, `delay`, `truncate`
**Inspect** `isEmpty`, `length`, `head`, `tryHead`, `last`, `tryLast`, `tail`, `item`, `tryItem`, `exactlyOne`, `tryExactlyOne`, `indexed`
**Transform** `map`, `mapi`, `map2`, `mapi2`, `map3`, `mapFold`, `mapFoldBack`, `collect`, `choose`, `filter`, `where`, `rev`, `permute`, `transpose`
**Aggregate** `fold`, `fold2`, `foldBack`, `foldBack2`, `reduce`, `reduceBack`, `scan`, `scanBack`, `sum`, `sumBy`, `average`, `averageBy`, `max`, `maxBy`, `min`, `minBy`, `countBy`
**Search** `exists`, `exists2`, `forall`, `forall2`, `contains`, `find`, `findBack`, `tryFind`, `tryFindBack`, `findIndex`, `findIndexBack`, `tryFindIndex`, `tryFindIndexBack`, `pick`, `tryPick`
**Structure** `append`, `concat`, `groupBy`, `splitInto`, `chunkBySize`, `windowed`, `pairwise`, `insertAt`, `insertManyAt`, `removeAt`, `removeManyAt`, `updateAt`
**Order** `sort`, `sortBy`, `sortWith`, `sortDescending`, `sortByDescending`, `compareWith`
**Dedupe** `distinct`, `distinctBy`, `except`
**Pair** `zip`, `zip3`, `allPairs`
**Slice** `take`, `takeWhile`, `skip`, `skipWhile`, `truncate`
**Effect** `iter`, `iteri`, `iter2`, `iteri2`
**Convert** `toList`, `toArray`
**Random** `randomShuffle`(+`With`/`By`), `randomChoice`(+`With`/`By`), `randomChoices`(+`With`/`By`), `randomSample`(+`With`/`By`)

**Deliberately absent** (verified): no `Seq.partition`, no `Seq.partitionWith` (even though `List`/`Array`/`Set` gained it in Core 10), no `Seq.unzip`/`unzip3`, no `Seq.splitAt`, no `Seq.sortInPlace`, no `Seq.copy`. Partitioning and unzipping cannot be done lazily in one pass without buffering, so FSharp.Core makes you choose:

```fsharp
// Partition a seq: materialize, or filter twice
let yes, no = xs |> List.ofSeq |> List.partition p
let yes = xs |> Seq.filter p            // two passes over the source
let no  = xs |> Seq.filter (p >> not)
```

`Seq` **does** have `cache`, `cast`, `delay`, `readonly`, `initInfinite`, which the eager modules lack.

## Eager vs lazy, function by function

| Lazy (returns immediately) | Eager (enumerates now) |
|:--|:--|
| `map`, `mapi`, `filter`, `choose`, `collect`, `append`, `concat`, `zip`, `indexed`, `pairwise`, `windowed`, `chunkBySize`, `scan`, `take`, `takeWhile`, `skip`, `skipWhile`, `truncate`, `cache`, `delay`, `distinct`, `distinctBy`, `except`, `insertAt`, `removeAt`, `updateAt` | `length`, `isEmpty`*, `head`, `last`, `item`, `exactlyOne`, `fold`, `reduce`, `sum`, `average`, `max`, `min`, `countBy`, `groupBy`, `sort*`, `rev`, `toList`, `toArray`, `iter`, `exists`**, `forall`**, `find`**, `contains`** |

\* `isEmpty` pulls at most one element. \** short-circuit: they stop at the first decisive element.

Note that `sort`, `rev`, `groupBy`, and `countBy` must buffer everything — they return a `seq` but are **not** streaming. `distinct` and `except` are lazy in output but accumulate a hash set of everything seen.

## `Seq.cache` — memoize an expensive or effectful sequence

```fsharp
let expensive = seq { for i in 1..5 -> (printfn "computing %d" i; i * i) }
let cached = Seq.cache expensive

cached |> Seq.take 3 |> Seq.toList    // computes 1,2,3
cached |> Seq.toList                  // computes only 4,5 — 1..3 are remembered
```

`Seq.cache` is thread-safe and incremental: it computes each element at most once, lazily. Use it when a sequence is expensive, effectful, or enumerated more than once but you still want laziness. Use `List.ofSeq`/`Array.ofSeq` instead when you will certainly consume all of it.

`Seq.readonly` wraps a sequence so callers cannot downcast to the underlying mutable collection — a cheap defensive measure when exposing an internal `ResizeArray` as `seq`.

## Infinite sequences

```fsharp
Seq.initInfinite (fun i -> i * i)                      // 0, 1, 4, 9, ...
Seq.unfold (fun (a, b) -> Some (a, (b, a + b))) (0, 1) // Fibonacci
seq { let mutable i = 0 in while true do yield i; i <- i + 1 }

// Always bound them before consuming
Seq.initInfinite id |> Seq.filter (fun n -> n % 7 = 0) |> Seq.take 5 |> Seq.toList
```

`Seq.unfold : ('State -> ('T * 'State) option) -> 'State -> 'T seq` is the general lazy generator: return `Some (element, nextState)` to continue, `None` to stop. It is the dual of `fold` and the cleanest way to express "keep going until".

```fsharp
// Paginated API as a lazy sequence
let pages fetch =
    Seq.unfold (fun cursor ->
        match cursor with
        | None -> None
        | Some c ->
            let page, next = fetch c
            Some (page, next)) (Some initialCursor)
```

`Seq.initInfinite` and `Seq.length` together will hang forever — guard with `take`/`truncate` first.

## `seq { }` computation expression

```fsharp
seq {
    yield 1                       // single element
    yield! [2; 3]                 // splice another sequence
    for x in 1..3 do
        if x % 2 = 1 then yield x * 10
    // `yield` is implicit in simple comprehensions:
    for x in 1..3 -> x * 100
}
```

- `[F# 9]` an empty body `seq { }` is legal and calls `Zero`.
- `[F# 10]` bare `{ 1..10 }` without `seq` warns (FS3873) — always write `seq { 1..10 }`.
- `try…with` is allowed inside `seq { }` (F# 8+); `use` works for per-enumeration disposal.
- Recursive sequence expressions with `yield!` are elegant but build deep enumerator chains; for deep trees prefer an explicit stack.

## Performance: fusion vs buffering

```fsharp
// Three passes, two intermediate arrays
xs |> Array.map f |> Array.filter p |> Array.sum

// One pass, no intermediates
xs |> Seq.map f |> Seq.filter p |> Seq.sum
```

Every element pays a virtual `MoveNext`/`Current` dispatch **per stage**, so `Seq` trades allocation for dispatch. Benchmarked on **.NET 10.0.15 / FSharp.Core 10.1** (see [performance.md](performance.md) for the full table), the crossover is governed by **stage count, not collection size**:

- **1–2 stages** → eager `Array`/`List` is 3–8× faster at every size tested (10, 50, 1000).
- **≥ 3 stages** → `Seq` wins, already at 50 elements (46.3 ms vs 81.1 ms), and allocates ~18× less at 1000 elements.
- **Hot numeric kernel** → neither; an indexed `for` loop over an array beat both by ~9× (5.5 ms vs 48–50 ms on 2M elements).

The same pattern held on .NET 8, which is why it is worth trusting.

So the common advice "`Seq` only pays off on large collections" is wrong — one `Array.filter` in the middle of a pipeline allocates more than the dispatch costs. Always measure; `[Core 11]` inlines collection callbacks, which shifts the balance back toward eager.

## Pitfalls

- **Double enumeration.** `let n = Seq.length s` then `Seq.map f s` enumerates twice. Materialize once.
- **`Seq.length` on an infinite or IO sequence** hangs or re-reads the file.
- **Side effects in `Seq.map`** happen per enumeration, not once. Use `Seq.iter` for effects, or materialize.
- **`Seq.head` on a filtered empty sequence** throws `ArgumentException`; use `Seq.tryHead`.
- **`Seq.take n` throws if fewer than `n` elements** — at enumeration time, not at call time, so the exception appears far from the `take`. `Seq.truncate` is the tolerant form.
- **Disposal:** a `seq` over a `StreamReader` only disposes if fully enumerated or wrapped in `use` inside `seq { }`. Partial enumeration (`Seq.take`) can leave handles open until GC.
- **Captured mutable state** makes a sequence non-deterministic across enumerations; `Seq.cache` freezes the first run's values.
- **`Seq.sortBy` is not streaming** — it buffers the whole sequence. On an infinite sequence it hangs.
- **`for x in xs do` over a `seq` with an exception mid-stream** leaves the enumerator undisposed unless F# generates the `try…finally` (it does for `for`, not for manual `GetEnumerator`).
