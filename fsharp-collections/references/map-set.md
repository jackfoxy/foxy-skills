# `Map`, `Set`, and the hash-table alternatives

Both `Map` and `Set` are **immutable balanced binary trees**: O(log n) operations, structural sharing on update, **ordered** iteration, and structural equality. Both require `'Key`/`'T : comparison`.

## `Map<'Key,'Value>` — 31 functions (verified on Core 10.1; unchanged from Core 8)

| Function | Signature |
|:--|:--|
| `add` | `'K -> 'V -> Map<'K,'V> -> Map<'K,'V>` |
| `change` | `'K -> ('V option -> 'V option) -> Map<'K,'V> -> Map<'K,'V>` |
| `containsKey` | `'K -> Map<'K,'V> -> bool` |
| `count` | `Map<'K,'V> -> int` (O(1)) |
| `empty` | `Map<'K,'V>` |
| `exists` / `forall` | `('K -> 'V -> bool) -> Map<'K,'V> -> bool` |
| `filter` | `('K -> 'V -> bool) -> Map<'K,'V> -> Map<'K,'V>` |
| `find` | `'K -> Map<'K,'V> -> 'V` — **throws** `KeyNotFoundException` |
| `tryFind` | `'K -> Map<'K,'V> -> 'V option` |
| `findKey` / `tryFindKey` | `('K -> 'V -> bool) -> Map<'K,'V> -> 'K` / `'K option` |
| `fold` | `('S -> 'K -> 'V -> 'S) -> 'S -> Map<'K,'V> -> 'S` |
| `foldBack` | `('K -> 'V -> 'S -> 'S) -> Map<'K,'V> -> 'S -> 'S` |
| `isEmpty` | `Map<'K,'V> -> bool` |
| `iter` | `('K -> 'V -> unit) -> Map<'K,'V> -> unit` |
| `keys` / `values` | `Map<'K,'V> -> ICollection<'K>` / `ICollection<'V>` |
| `map` | `('K -> 'V -> 'U) -> Map<'K,'V> -> Map<'K,'U>` — maps **values**, keys unchanged |
| `maxKeyValue` / `minKeyValue` | `Map<'K,'V> -> 'K * 'V` |
| `ofArray` / `ofList` / `ofSeq` | `('K * 'V) … -> Map<'K,'V>` |
| `partition` | `('K -> 'V -> bool) -> Map<'K,'V> -> Map<'K,'V> * Map<'K,'V>` |
| `pick` / `tryPick` | `('K -> 'V -> 'U option) -> Map<'K,'V> -> 'U` / `'U option` |
| `remove` | `'K -> Map<'K,'V> -> Map<'K,'V>` (no-op if absent) |
| `toArray` / `toList` / `toSeq` | `Map<'K,'V> -> ('K * 'V) …` — **key-ordered** |

**Not present** (verified on both 8 and 10.1): no `Map.union`/`merge`, no `Map.choose`, no `Map.mapKeys`, no `Map.tryItem`, no `Map.sum`, no `Map.partitionWith`. Write them:

```fsharp
module Map =
    /// Right-biased union: entries of b win.
    let union a b = Map.fold (fun acc k v -> Map.add k v acc) a b
    /// Merge with an explicit collision resolver.
    let mergeWith f a b =
        Map.fold (fun acc k v ->
            match Map.tryFind k acc with
            | Some existing -> Map.add k (f existing v) acc
            | None -> Map.add k v acc) a b
    let choose f m =
        Map.fold (fun acc k v -> match f k v with Some u -> Map.add k u acc | None -> acc) Map.empty m
    let mapKeys f m = m |> Map.toSeq |> Seq.map (fun (k, v) -> f k, v) |> Map.ofSeq
```

### `Map.change` — the one to reach for

```fsharp
// Counter: increment or insert, one traversal
let bump key m =
    m |> Map.change key (function Some n -> Some (n + 1) | None -> Some 1)

// Remove conditionally
m |> Map.change key (function Some v when v <= 0 -> None | x -> x)

// Append to a bucket
let addTo key item m =
    m |> Map.change key (function Some xs -> Some (item :: xs) | None -> Some [item])
```

`Map.change` replaces the `tryFind` + `add` pair and expresses insert/update/delete in one pass. Prefer it over:

```fsharp
let n = defaultArg (Map.tryFind key m) 0      // two traversals
Map.add key (n + 1) m
```

### Indexer and members

```fsharp
m[key]                     // = Map.find, throws if missing
m.TryFind key              // = Map.tryFind
m.ContainsKey key
m.Count
m.Item                     // indexer
m |> Map.toList            // ordered by key
for KeyValue (k, v) in m do ...        // KeyValue active pattern destructures
```

### Ordering guarantee

Iteration, `toList`, `toSeq`, `keys`, `values`, `fold` all follow **ascending key order**. That is a real feature — deterministic output, range scans via `Map.filter`, and `minKeyValue`/`maxKeyValue` in O(log n). A `Dictionary` gives none of it.

## `Set<'T>` — 33 functions (verified on Core 10.1; 32 on Core 8 — `partitionWith` was added)

| Group | Functions |
|:--|:--|
| Construct | `empty`, `singleton`, `ofList`, `ofArray`, `ofSeq` |
| Inspect | `isEmpty`, `count`, `contains`, `minElement`, `maxElement` |
| Modify | `add`, `remove` |
| Algebra | `union`, `unionMany`, `intersect`, `intersectMany`, `difference` |
| Relations | `isSubset`, `isSuperset`, `isProperSubset`, `isProperSuperset` |
| Query | `exists`, `forall`, `filter`, `partition`, `partitionWith` `[Core 10]`, `fold`, `foldBack`, `iter`, `map` |
| Convert | `toList`, `toArray`, `toSeq` |

**Not present** (verified): no `Set.choose`, `Set.collect`, `Set.tryFind`, `Set.pick`, `Set.sum`, `Set.countBy`. `Set.partitionWith` *is* present from Core 10. Route through `Seq` when you need them:

```fsharp
s |> Seq.choose f |> Set.ofSeq
s |> Seq.sumBy f
```

### Set algebra and operators

```fsharp
let a = set [1; 2; 3]
let b = set [3; 4]

Set.union a b              // {1;2;3;4}
a + b                      // same
Set.difference a b         // {1;2}
a - b                      // same
Set.intersect a b          // {3}
Set.isSubset a b           // false
Set.unionMany [a; b; set [9]]

a |> Set.map ((*) 2)       // note: may SHRINK the set if f is not injective
```

`Set.map` deduplicates the image — `set [1; -1] |> Set.map abs` has one element. That is correct set semantics and a frequent surprise.

Iteration is in ascending order; `minElement`/`maxElement` are O(log n) and throw on empty.

## `Map`/`Set` vs hash tables

| | `Map`/`Set` | `dict`/`readOnlyDict` | `Dictionary`/`HashSet` |
|:--|:--|:--|:--|
| Lookup | O(log n) | O(1) | O(1) |
| Mutable | no | **no** (throws) | yes |
| Persistent (cheap copy-with-change) | **yes** | no | no |
| Ordered iteration | **yes** | no | no |
| Structural equality (`=`) | **yes** | no | no |
| Requires | `comparison` | `equality` | `equality` |
| Thread-safe for reads | yes (immutable) | yes | yes if never mutated |

```fsharp
// Fast read-only lookup table, built once
let lookup = dict [ "a", 1; "b", 2 ]            // IDictionary; Add/Remove THROW
lookup["a"]
match lookup.TryGetValue "c" with
| true, v -> Some v
| _ -> None

let ro = readOnlyDict [ "a", 1 ]                // IReadOnlyDictionary

// Maximum throughput, encapsulated mutation
let counts = System.Collections.Generic.Dictionary<string, int>()
for w in words do
    counts[w] <- (match counts.TryGetValue w with true, n -> n + 1 | _ -> 1)

// Fast membership
let seen = System.Collections.Generic.HashSet<string>(words)
seen.Contains "x"
```

Decision rule: **`Map`/`Set` by default** (persistence, equality, ordering, no aliasing bugs). Switch to `Dictionary`/`HashSet` when a profiler shows lookup dominating, the table is built once and read many times, and it never escapes as mutable state. Use `dict`/`readOnlyDict` for a one-shot immutable fast lookup table — it is a hash table with the mutation API wired to throw.

## `System.Collections.Immutable`

`ImmutableDictionary`, `ImmutableHashSet`, `ImmutableArray`, `ImmutableList` give persistence **with** hashing (O(1)-ish lookup, O(log32 n) update). Use them when you need persistence and the keys are only equatable, not comparable, or when interoperating with .NET libraries that expect them. They lack F#'s structural equality (`=` compares references), so `Map`/`Set` remain better for F#-internal domain values and tests.

```fsharp
open System.Collections.Immutable
let d = ImmutableDictionary.CreateRange [ KeyValuePair("a", 1) ]
let d2 = d.SetItem("b", 2)        // persistent
d = d2                            // reference comparison — NOT structural
```

## Idioms

```fsharp
// Frequency table
let freq = words |> Seq.countBy id |> Map.ofSeq

// Group into buckets
let byInitial = words |> Seq.groupBy (fun w -> w[0]) |> Map.ofSeq

// Index a list of records by key (last duplicate wins!)
let byId = people |> List.map (fun p -> p.Id, p) |> Map.ofList

// Safe lookup with a default
let get key m = m |> Map.tryFind key |> Option.defaultValue 0

// Invert a map (collisions collapse)
let inverted = m |> Map.toSeq |> Seq.map (fun (k, v) -> v, k) |> Map.ofSeq

// Range scan exploits ordering
let inRange lo hi m = m |> Map.filter (fun k _ -> k >= lo && k <= hi)

// Set-based deduplication that preserves nothing about order
let unique = xs |> Set.ofList |> Set.toList     // sorted, deduped
let uniqueKeepOrder = xs |> List.distinct       // original order
```

## Pitfalls

- **`Map.ofList` silently keeps the LAST duplicate key.** Indexing a list with duplicate keys loses data with no warning. Check first: `xs |> List.countBy fst |> List.filter (snd >> (>) 1)`.
- **`Map.find`/`m[key]` throw**; `Map.tryFind` is the library-code default.
- **`Map.map` maps values, not keys** — the signature takes the key too, but you cannot change it.
- **No `Map.union` in FSharp.Core.** Hand-rolled versions must declare their bias (which side wins); fold direction decides it.
- **`Set.map` can shrink the set** for non-injective functions.
- **`Map`/`Set` require `comparison`, not just `equality`.** A key type containing a function, or a record with `[<NoComparison>]`, will not compile as a key. `Dictionary`/`HashSet` only need equality.
- **Ordering comes from `compare`, so `NaN` keys and custom `[<CustomComparison>]` change iteration order** — and a comparison that is not a total order corrupts the tree.
- **`Map.count` is O(1), `Seq.length (Map.toSeq m)` is O(n)** and allocates tuples.
- **Persistence is not free:** `Map.add` in a tight loop allocates O(log n) nodes each time. To build a large map, accumulate into a `Dictionary` and convert once, or `Map.ofSeq` the whole input.
- **`dict` returns something that throws `NotSupportedException` on `Add`/`Remove`** (verified) — it is typed `IDictionary` and so *looks* mutable. Use `readOnlyDict` when the signature should tell the truth.
- **`Map`/`Set` keys need `comparison`, not merely `equality`** (verified): `Map<StringBuilder, _>` is a *compile* error while `Dictionary<StringBuilder, _>` is fine. Anything `[<NoComparison>]`, or containing a function, is unusable as a `Map` key.
