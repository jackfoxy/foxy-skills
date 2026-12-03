# `List` — immutable singly-linked list

```fsharp
type 'T list = [] | (::) of 'T * 'T list
```

Persistent, structurally shared on the tail, structurally comparable, and the natural target of pattern matching. **122 public functions** on FSharp.Core 10.1 (verified by reflection; 121 on Core 8 — `partitionWith` was added).

## Full surface

Grouped by purpose; names are the F# (camelCase) spellings.

**Construct** `empty`, `singleton`, `init`, `replicate`, `unfold`, `ofArray`, `ofSeq`
**Inspect** `isEmpty`, `length`, `head`, `tryHead`, `last`, `tryLast`, `tail`, `item`, `tryItem`, `exactlyOne`, `tryExactlyOne`, `indexed`
**Transform** `map`, `mapi`, `map2`, `mapi2`, `map3`, `mapFold`, `mapFoldBack`, `collect`, `choose`, `filter`, `where`, `rev`, `permute`, `transpose`
**Aggregate** `fold`, `fold2`, `foldBack`, `foldBack2`, `reduce`, `reduceBack`, `scan`, `scanBack`, `sum`, `sumBy`, `average`, `averageBy`, `max`, `maxBy`, `min`, `minBy`, `countBy`
**Search** `exists`, `exists2`, `forall`, `forall2`, `contains`, `find`, `findBack`, `tryFind`, `tryFindBack`, `findIndex`, `findIndexBack`, `tryFindIndex`, `tryFindIndexBack`, `pick`, `tryPick`
**Structure** `append`, `concat`, `partition`, `partitionWith` `[Core 10]`, `groupBy`, `splitAt`, `splitInto`, `chunkBySize`, `windowed`, `pairwise`, `insertAt`, `insertManyAt`, `removeAt`, `removeManyAt`, `updateAt`
**Order** `sort`, `sortBy`, `sortWith`, `sortDescending`, `sortByDescending`, `compareWith`
**Dedupe** `distinct`, `distinctBy`, `except`
**Pair** `zip`, `zip3`, `unzip`, `unzip3`, `allPairs`
**Slice** `take`, `takeWhile`, `skip`, `skipWhile`, `truncate`
**Effect** `iter`, `iteri`, `iter2`, `iteri2`
**Convert** `toArray`, `toSeq`
**Random** `randomShuffle`, `randomShuffleWith`, `randomShuffleBy`, `randomChoice`(+`With`/`By`), `randomChoices`(+`With`/`By`), `randomSample`(+`With`/`By`)

**Not present** (and why): no `set`/`update-in-place` (immutable), no `sortInPlace` (immutable), no `copy`/`fill`/`zeroCreate`/`getSubArray` (not an array), no `cache`/`delay`/`readOnly` (not lazy), no `partition` on more than a bool predicate.

`List` has `splitAt` and `unzip`, which **`Seq` lacks**; and `tail`, which arrays make awkward.

## Pattern matching is the point

```fsharp
let rec sum xs =
    match xs with
    | [] -> 0
    | head :: tail -> head + sum tail            // NOT tail-recursive

// Tail-recursive with an accumulator
let sumFast xs =
    let rec go acc = function
        | [] -> acc
        | h :: t -> go (acc + h) t
    go 0 xs

// Fixed-shape matching
match xs with
| [] -> "empty"
| [ x ] -> sprintf "one: %A" x
| [ x; y ] -> sprintf "two: %A %A" x y
| x :: _ :: _ :: _ -> sprintf "three or more, starts %A" x

// Structural patterns compose with guards and as-bindings
match xs with
| (first :: _) as all when List.length all > 3 -> first
| _ -> 0
```

For deep recursion prefer `fold`/`foldBack` or an accumulator — the non-tail-recursive form above blows the stack around 10⁵–10⁶ elements. `List.foldBack` is implemented without deep recursion, so it is safe where hand-rolled right-folds are not.

## Idioms

```fsharp
// Build by prepending, reverse once — O(n) total instead of O(n²)
let build n =
    let rec go acc i = if i > n then List.rev acc else go (i :: acc) (i + 1)
    go [] 1

// choose = map + filter in one pass, no intermediate
["1"; "x"; "3"] |> List.choose (fun s -> match Int32.TryParse s with true, n -> Some n | _ -> None)

// collect = bind / flatMap
[1; 2; 3] |> List.collect (fun n -> [n; n * 10])        // [1; 10; 2; 20; 3; 30]

// mapFold threads state through a map
[1; 2; 3] |> List.mapFold (fun acc x -> x + acc, x + acc) 0   // ([1; 3; 6], 6)

// groupBy / countBy
["apple"; "avocado"; "beet"] |> List.groupBy (fun s -> s[0])  // [('a', [...]); ('b', [...])]
["a"; "b"; "a"] |> List.countBy id                            // [("a", 2); ("b", 1)]

// Multi-key sort: sortBy on a tuple, descending via negation or sortWith
people |> List.sortBy (fun p -> p.LastName, p.FirstName)
people |> List.sortWith (fun a b ->
    match compare b.Score a.Score with 0 -> compare a.Name b.Name | c -> c)

// partitionWith [Core 10]: split AND transform, different type per side
[1; 2; 3; 4] |> List.partitionWith (fun x -> if x % 2 = 0 then Choice1Of2 x else Choice2Of2 (string x))
// ([2; 4], ["1"; "3"])   — partition cannot change the element type

// Windowing and chunking
[1..6] |> List.windowed 3        // [[1;2;3]; [2;3;4]; [3;4;5]; [4;5;6]]
[1..6] |> List.chunkBySize 2     // [[1;2]; [3;4]; [5;6]]
[1..6] |> List.pairwise          // [(1,2); (2,3); (3,4); (4,5); (5,6)]
[1..6] |> List.splitInto 3       // [[1;2]; [3;4]; [5;6]]  (balanced)
```

## Cost traps specific to `List`

| Written | Cost | Instead |
|:--|:--|:--|
| `xs |> List.item i` in a loop | O(n) each → O(n²) — measured 307 ms vs 0.0 ms for 20 000 | convert to `array` once |
| `List.length xs` in a predicate/loop guard | O(n) each | hoist it, or use `isEmpty`/pattern match |
| `xs @ [x]` to append | O(n) per element → O(n²) — measured 3119 ms / 6.25 GB vs 3.4 ms / 1.2 MB | prepend + `List.rev`, or `ResizeArray` |
| `xs |> List.rev |> List.head` | O(n) | `List.last` |
| `List.length xs = 0` | O(n) | `List.isEmpty xs` |
| `xs |> List.filter p |> List.length` | two passes | `xs |> List.filter p |> ...` once, or `List.sumBy (fun x -> if p x then 1 else 0)` |
| repeated `List.contains` over a big list | O(n) each | build a `Set`/`HashSet` once |

```fsharp
// Classic O(n^2)
let bad xs = xs |> List.fold (fun acc x -> acc @ [f x]) []
// O(n)
let good xs = xs |> List.map f
```

## Throwing vs `try`

```fsharp
List.head []            // ArgumentException
List.tryHead []         // None
List.find p xs          // KeyNotFoundException when nothing matches
List.tryFind p xs       // None
List.item 99 [1]        // ArgumentException
List.tryItem 99 [1]     // None
List.take 5 [1; 2]      // InvalidOperationException — not enough elements
List.truncate 5 [1; 2]  // [1; 2] — tolerant
List.skip 5 [1; 2]      // InvalidOperationException
List.max []             // ArgumentException
List.average ([]: float list)  // ArgumentException
List.exactlyOne [1; 2]  // ArgumentException
List.sum [Int32.MaxValue; 1]   // OverflowException — sum is CHECKED
```

**`sum` is checked arithmetic even though `+` is not** (verified on FSharp.Core 8). `Int32.MaxValue + 1` wraps silently; `List.sum [Int32.MaxValue; 1]` throws `OverflowException`. Aggregating `int` data at scale wants `List.sumBy int64`.

In library code reach for `tryHead`/`tryFind`/`tryItem`/`truncate`. `take`/`skip` throwing on short input is the single most common accidental exception in F# pipelines — `truncate` is the safe `take`, and there is no safe `skip` (write `if List.length xs <= n then [] else List.skip n xs`, measuring length once).

## Equality, comparison, hashing

```fsharp
[1; 2] = [1; 2]                       // true — structural
compare [1; 2] [1; 3]                 // -1 — lexicographic
[ [1]; [] ] |> List.sort              // works: lists are comparable
Set.ofList [ [1]; [1] ] |> Set.count  // 1
```

Requires the element type to be comparable/equatable; a list of records containing functions has neither. `List.distinct`, `contains`, `except`, `countBy`, `groupBy` all use structural equality/hashing — custom equality on the element type changes their behaviour.

## Interop

```fsharp
List.toArray xs
List.toSeq xs                       // free — a list IS an IEnumerable
List.ofSeq someEnumerable           // forces the sequence
System.Linq.Enumerable.ToList xs    // .NET List<T> — rarely what you want
ResizeArray xs                      // ResizeArray from any seq
```

A `'T list` is passed to C# as `FSharpList<T>`, which implements `IEnumerable<T>`. `[Core 9]` C# can construct F# lists with collection expressions (`FSharpList<int> xs = [1, 2, 3]`).

## When `list` is the wrong choice

- You index, slice, or sort large data repeatedly → `array`.
- You accumulate across a long loop → `ResizeArray`, then `.ToArray()`/`List.ofSeq` once.
- The source is IO-backed or unbounded → `seq`.
- You need keyed lookup → `Map`/`Dictionary`.
- You need millions of elements → `array` (a list costs ~24 bytes of object header + pointer per cell, and destroys cache locality).
