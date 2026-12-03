// Map and Set: change, the duplicate-key trap, the missing functions,
// set algebra, and the hash-table alternatives.
//   dotnet fsi 04-map-set.fsx

open System
open System.Collections.Generic

// ---------- the functions FSharp.Core does NOT ship ----------
// Verified absent on FSharp.Core 8: Map.union, Map.merge, Map.choose, Map.mapKeys,
// Set.choose, Set.collect, Set.tryFind, Set.sum.

module Map =
    /// Right-biased union: entries from `b` win on collision.
    let union a b = Map.fold (fun acc k v -> Map.add k v acc) a b
    /// Merge with an explicit collision resolver — no hidden bias.
    let mergeWith f a b =
        Map.fold (fun acc k v ->
            match Map.tryFind k acc with
            | Some existing -> Map.add k (f existing v) acc
            | None -> Map.add k v acc) a b
    let choose f m =
        Map.fold (fun acc k v -> match f k v with Some u -> Map.add k u acc | None -> acc) Map.empty m
    let mapKeys f m = m |> Map.toSeq |> Seq.map (fun (k, v) -> f k, v) |> Map.ofSeq

printfn "--- Map.change: insert / update / delete in ONE traversal ---"
let bump key m = m |> Map.change key (function Some n -> Some (n + 1) | None -> Some 1)
let counts = [ "a"; "b"; "a"; "c"; "a" ] |> List.fold (fun m w -> bump w m) Map.empty
printfn "  counts              : %A" (Map.toList counts)

// Delete conditionally
let decayed = counts |> Map.change "b" (function Some v when v <= 1 -> None | x -> x)
printfn "  after decaying 'b'  : %A" (Map.toList decayed)

// Append into a bucket
let addTo key item m = m |> Map.change key (function Some xs -> Some (item :: xs) | None -> Some [ item ])
let buckets = [ "x", 1; "y", 2; "x", 3 ] |> List.fold (fun m (k, v) -> addTo k v m) Map.empty
printfn "  buckets             : %A" (Map.toList buckets)

// The two-traversal version people write instead:
let bumpSlow key m = Map.add key (defaultArg (Map.tryFind key m) 0 + 1) m
printfn "  same via tryFind+add: %A" (Map.toList ([ "a"; "a" ] |> List.fold (fun m w -> bumpSlow w m) Map.empty))

printfn "\n--- THE TRAP: Map.ofList silently keeps the LAST duplicate ---"
type Person = { Id: int; Name: string }
let people = [ { Id = 1; Name = "ada" }; { Id = 2; Name = "bo" }; { Id = 1; Name = "SHADOWED" } ]
let byId = people |> List.map (fun p -> p.Id, p) |> Map.ofList
printfn "  %d people -> %d map entries" people.Length (Map.count byId)
printfn "  Id 1 resolved to    : %s   <- 'ada' was lost with no warning" byId[1].Name

// Detect duplicates before indexing
let dupes = people |> List.countBy (fun p -> p.Id) |> List.filter (fun (_, n) -> n > 1)
printfn "  duplicate keys      : %A" dupes

// Or keep them all
let grouped = people |> List.groupBy (fun p -> p.Id) |> Map.ofList
printfn "  grouped (lossless)  : %A" (grouped |> Map.map (fun _ v -> v |> List.map (fun p -> p.Name)) |> Map.toList)

printfn "\n--- union / merge need an explicit bias ---"
let a = Map.ofList [ "x", 1; "y", 2 ]
let b = Map.ofList [ "y", 20; "z", 30 ]
printfn "  union a b (b wins)  : %A" (Map.union a b |> Map.toList)
printfn "  union b a (a wins)  : %A" (Map.union b a |> Map.toList)
printfn "  mergeWith (+)       : %A" (Map.mergeWith (+) a b |> Map.toList)
printfn "  choose (keep >1)    : %A" (a |> Map.choose (fun _ v -> if v > 1 then Some (v * 100) else None) |> Map.toList)
printfn "  mapKeys toUpper     : %A" (a |> Map.mapKeys (fun k -> k.ToUpperInvariant()) |> Map.toList)

printfn "\n--- Map is ORDERED; that is the feature Dictionary lacks ---"
let scores = Map.ofList [ "zoe", 9; "ada", 7; "mel", 8 ]
printfn "  toList (key order)  : %A" (Map.toList scores)
printfn "  keys                : %A" (scores |> Map.keys |> List.ofSeq)
printfn "  minKeyValue         : %A" (Map.minKeyValue scores)
printfn "  maxKeyValue         : %A" (Map.maxKeyValue scores)
printfn "  range scan 'b'..'z' : %A" (scores |> Map.filter (fun k _ -> k >= "b" && k <= "z") |> Map.toList)
printfn "  fold is in key order: %s" (scores |> Map.fold (fun acc k _ -> acc + k + " ") "")
for KeyValue (k, v) in scores do printf "  [%s=%d]" k v
printfn ""

printfn "\n--- Map lookup: find throws, tryFind does not ---"
printfn "  tryFind 'nope'      : %A" (Map.tryFind "nope" scores)
try scores["nope"] |> ignore
with :? KeyNotFoundException -> printfn "  scores[\"nope\"]      -> KeyNotFoundException"
printfn "  with a default      : %d" (scores |> Map.tryFind "nope" |> Option.defaultValue 0)
printfn "  tryPick             : %A" (scores |> Map.tryPick (fun k v -> if v > 8 then Some k else None))
printfn "  tryFindKey          : %A" (scores |> Map.tryFindKey (fun _ v -> v = 8))

printfn "\n--- Set algebra ---"
let s1 = set [ 1; 2; 3; 4 ]
let s2 = set [ 3; 4; 5 ]
printfn "  union               : %A" (Set.union s1 s2 |> Set.toList)
printfn "  s1 + s2 (operator)  : %A" (s1 + s2 |> Set.toList)
printfn "  intersect           : %A" (Set.intersect s1 s2 |> Set.toList)
printfn "  difference          : %A" (Set.difference s1 s2 |> Set.toList)
printfn "  s1 - s2 (operator)  : %A" (s1 - s2 |> Set.toList)
printfn "  isSubset {3;4} s1   : %b" (Set.isSubset (set [ 3; 4 ]) s1)
printfn "  isProperSubset s1 s1: %b" (Set.isProperSubset s1 s1)
printfn "  unionMany           : %A" (Set.unionMany [ s1; s2; set [ 9 ] ] |> Set.toList)
printfn "  minElement/max      : %d / %d" (Set.minElement s1) (Set.maxElement s1)

printfn "\n--- Set.map can SHRINK the set (correct set semantics) ---"
let signed = set [ 1; -1; 2; -2 ]
printfn "  %A |> Set.map abs = %A  (4 -> %d elements)"
    (Set.toList signed) (signed |> Set.map abs |> Set.toList) (signed |> Set.map abs |> Set.count)

printfn "\n--- missing Set functions: route through Seq ---"
printfn "  choose via Seq      : %A" (s1 |> Seq.choose (fun x -> if x % 2 = 0 then Some (x * 10) else None) |> Set.ofSeq |> Set.toList)
printfn "  sumBy via Seq       : %d" (s1 |> Seq.sumBy id)
printfn "  tryFind via Seq     : %A" (s1 |> Seq.tryFind (fun x -> x > 3))

printfn "\n--- dedupe: Set sorts, List.distinct preserves order ---"
let raw = [ 3; 1; 2; 1; 3 ]
printfn "  Set.ofList          : %A  (sorted, deduped)" (raw |> Set.ofList |> Set.toList)
printfn "  List.distinct       : %A  (first-seen order)" (raw |> List.distinct)

printfn "\n--- structural equality: Map/Set have it, Dictionary does not ---"
printfn "  Map = Map           : %b" (Map.ofList [ (1, "a") ] = Map.ofList [ (1, "a") ])
printfn "  Set = Set           : %b" (set [ 1; 2 ] = set [ 2; 1 ])
let d1 = Dictionary<int, string>() in d1[1] <- "a"
let d2 = Dictionary<int, string>() in d2[1] <- "a"
printfn "  Dictionary = Dict   : %b  (reference equality)" (d1 = d2)
// Maps nest and compare structurally, which makes them great test fixtures
printfn "  nested maps equal   : %b" (Map.ofList [ ("k", set [ 1 ]) ] = Map.ofList [ ("k", set [ 1 ]) ])

printfn "\n--- `dict` LOOKS mutable but throws ---"
let fast = dict [ "a", 1; "b", 2 ]
printfn "  fast[\"a\"]           : %d" fast["a"]
printfn "  TryGetValue 'c'     : %A" (match fast.TryGetValue "c" with true, v -> Some v | _ -> None)
try fast.Add("c", 3)
with :? NotSupportedException -> printfn "  fast.Add            -> NotSupportedException  <- it is a read-only view"
let ro = readOnlyDict [ ("a", 1) ]
printfn "  readOnlyDict        : %d entry, no mutation API at all" ro.Count

printfn "\n--- encapsulated Dictionary for throughput ---"
let wordCounts (words: string seq) =
    let d = Dictionary<string, int>()
    for w in words do
        d[w] <- (match d.TryGetValue w with true, n -> n + 1 | _ -> 1)
    d |> Seq.map (fun kv -> kv.Key, kv.Value) |> Map.ofSeq      // freeze on the way out
printfn "  built mutably, returned immutable: %A"
    (wordCounts [ "a"; "b"; "a" ] |> Map.toList)

printfn "\n--- Map requires `comparison`, Dictionary only `equality` ---"
// StringBuilder is equatable (by reference) but not comparable, so:
//     Map.ofList [ StringBuilder(), 1 ]   // COMPILE ERROR: needs `comparison`
// while a hash table is happy with it.
let sbKeyed = Dictionary<Text.StringBuilder, int>()
let k = Text.StringBuilder "key"
sbKeyed[k] <- 1
printfn "  Dictionary<StringBuilder,_> works      : %d" sbKeyed[k]
printfn "  Map<StringBuilder,_> is a COMPILE error: keys need `comparison`, not just `equality`"
printfn "  (same for any type marked [<NoComparison>] or containing a function)"
