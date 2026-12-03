// The naming system in practice: choose, collect, fold, scan, groupBy,
// windowed, sort, throwing-vs-try, and the gaps between modules.
//   dotnet fsi 02-pipelines.fsx

open System

type Sale = { Region: string; Rep: string; Units: int; Price: decimal; Date: DateTime }

let sales =
    [ { Region = "West"; Rep = "ada";   Units = 3; Price = 10.00m; Date = DateTime(2026, 1, 5) }
      { Region = "West"; Rep = "bo";    Units = 7; Price = 10.00m; Date = DateTime(2026, 1, 9) }
      { Region = "East"; Rep = "cy";    Units = 2; Price = 25.00m; Date = DateTime(2026, 2, 1) }
      { Region = "East"; Rep = "ada";   Units = 9; Price = 25.00m; Date = DateTime(2026, 2, 8) }
      { Region = "North";Rep = "bo";    Units = 1; Price = 99.00m; Date = DateTime(2026, 3, 3) } ]

printfn "--- choose: map + filter in one pass ---"
// choose takes 'T -> 'U option, so the transform and the test are one function
let bigSaleReps = sales |> List.choose (fun s -> if s.Units > 2 then Some s.Rep else None)
printfn "reps with >2 units : %A" bigSaleReps
// The clumsy equivalent people write instead:
let same = sales |> List.filter (fun s -> s.Units > 2) |> List.map (fun s -> s.Rep)
printfn "same via filter+map: %A (equal: %b)" same (bigSaleReps = same)

printfn "\n--- collect: map then flatten (bind/flatMap) ---"
printfn "chars of reps      : %A" (sales |> List.collect (fun s -> List.ofSeq s.Rep) |> List.distinct)

printfn "\n--- fold / scan / reduce ---"
let revenue s = decimal s.Units * s.Price
printfn "fold total revenue : %M" (sales |> List.fold (fun acc s -> acc + revenue s) 0m)
printfn "sumBy (same)       : %M" (sales |> List.sumBy revenue)
printfn "scan running total : %A" (sales |> List.scan (fun acc s -> acc + revenue s) 0m)
printfn "reduce max units   : %d" (sales |> List.map (fun s -> s.Units) |> List.reduce max)
// foldBack reverses direction; note the argument order flips too
printfn "foldBack as strings: %s" (List.foldBack (fun s acc -> s.Rep + ":" + acc) sales "end")

printfn "\n--- mapFold: transform while threading state ---"
// Number each sale AND return the count, in one pass
let numbered, count =
    sales |> List.mapFold (fun i s -> (i, s.Rep), i + 1) 1
printfn "numbered           : %A" numbered
printfn "count              : %d" count

printfn "\n--- groupBy / countBy / partition ---"
let byRegion = sales |> List.groupBy (fun s -> s.Region)
for region, rows in byRegion do
    printfn "  %-6s %d sale(s), %M revenue" region rows.Length (rows |> List.sumBy revenue)
printfn "countBy rep        : %A" (sales |> List.countBy (fun s -> s.Rep))
let cheap, pricey = sales |> List.partition (fun s -> s.Price < 20m)
printfn "partition          : %d cheap / %d pricey" cheap.Length pricey.Length

// partitionWith [Core 10]: splits AND transforms, a different type per side.
// Verified present on FSharp.Core 10.1 for List/Array/Set (and Array.Parallel),
// and ABSENT from Seq and Map.
let names, totals =
    sales |> List.partitionWith (fun s ->
        if s.Price < 20m then Choice1Of2 s.Rep else Choice2Of2 (revenue s))
printfn "partitionWith      : names=%A totals=%A" names totals
printfn "  (partition cannot change the element type; partitionWith can)"

printfn "\n--- sorting: single key, tuple key, custom comparer, stability ---"
printfn "sortBy units       : %A" (sales |> List.sortBy (fun s -> s.Units) |> List.map (fun s -> s.Units))
printfn "sortByDescending   : %A" (sales |> List.sortByDescending (fun s -> s.Units) |> List.map (fun s -> s.Units))
// Multi-key: sort by a TUPLE
printfn "region then rep    : %A" (sales |> List.sortBy (fun s -> s.Region, s.Rep) |> List.map (fun s -> s.Region, s.Rep))
// Mixed directions need sortWith
let byRegionThenUnitsDesc =
    sales |> List.sortWith (fun a b ->
        match compare a.Region b.Region with
        | 0 -> compare b.Units a.Units          // descending
        | c -> c)
printfn "region ↑ units ↓   : %A" (byRegionThenUnitsDesc |> List.map (fun s -> s.Region, s.Units))

// List.sort / Array.sort are STABLE; Array.sortInPlace is NOT
let pairs = [| 1, "a"; 0, "b"; 1, "c"; 0, "d" |]
printfn "Array.sortBy fst   : %A  (stable)" (pairs |> Array.sortBy fst)
let inPlace = Array.copy pairs
Array.sortInPlaceBy fst inPlace
printfn "sortInPlaceBy fst  : %A  (no stability guarantee)" inPlace

printfn "\n--- windowed / pairwise / chunkBySize / splitInto ---"
let xs = [ 1..7 ]
printfn "windowed 3         : %A" (xs |> List.windowed 3)
printfn "pairwise           : %A" (xs |> List.pairwise)
printfn "chunkBySize 3      : %A" (xs |> List.chunkBySize 3)
printfn "splitInto 3        : %A" (xs |> List.splitInto 3)
printfn "splitAt 3          : %A" (xs |> List.splitAt 3)
// Deltas between consecutive values is the canonical pairwise use
printfn "deltas             : %A" (xs |> List.pairwise |> List.map (fun (a, b) -> b - a))

printfn "\n--- zip / unzip / allPairs / transpose ---"
printfn "zip                : %A" (List.zip [ 1; 2 ] [ "a"; "b" ])
printfn "unzip              : %A" (List.unzip [ 1, "a"; 2, "b" ])
printfn "allPairs           : %A" (List.allPairs [ 1; 2 ] [ "a"; "b" ])
printfn "transpose          : %A" (List.transpose [ [ 1; 2 ]; [ 3; 4 ] ])
// zip THROWS on length mismatch
try List.zip [ 1 ] [ "a"; "b" ] |> ignore
with :? ArgumentException -> printfn "zip mismatched     -> ArgumentException"

printfn "\n--- throwing vs try: the take/truncate trap ---"
let short = [ 1; 2 ]
printfn "truncate 5         : %A  (tolerant)" (List.truncate 5 short)
try List.take 5 short |> ignore
with :? InvalidOperationException -> printfn "take 5             -> InvalidOperationException"
try List.skip 5 short |> ignore
with :? ArgumentException | :? InvalidOperationException -> printfn "skip 5             -> exception"
printfn "tryHead []         : %A" (List.tryHead ([]: int list))
try List.head ([]: int list) |> ignore with :? ArgumentException -> printfn "head []            -> ArgumentException"
printfn "tryFind (>99)      : %A" (xs |> List.tryFind (fun x -> x > 99))
try xs |> List.find (fun x -> x > 99) |> ignore
with :? Collections.Generic.KeyNotFoundException -> printfn "find (>99)         -> KeyNotFoundException"
printfn "tryItem 99         : %A" (List.tryItem 99 xs)
printfn "tryExactlyOne [1;2]: %A" (List.tryExactlyOne [ 1; 2 ])

// A safe skip, since FSharp.Core has none
let safeSkip n xs = if List.length xs <= n then [] else List.skip n xs
printfn "safeSkip 5         : %A" (safeSkip 5 short)

printfn "\n--- module gaps: Seq has no partition/unzip/splitAt ---"
let someSeq = seq { 1..6 }
// Seq.partition does not exist — materialize, or filter twice
let evens, odds = someSeq |> List.ofSeq |> List.partition (fun x -> x % 2 = 0)
printfn "partition via List : %A / %A" evens odds
printfn "filter twice       : %A / %A"
    (someSeq |> Seq.filter (fun x -> x % 2 = 0) |> Seq.toList)
    (someSeq |> Seq.filter (fun x -> x % 2 <> 0) |> Seq.toList)

printfn "\n--- distinct / distinctBy / except ---"
printfn "distinct           : %A" ([ 1; 2; 2; 3; 1 ] |> List.distinct)
printfn "distinctBy abs     : %A" ([ 1; -1; 2; -2 ] |> List.distinctBy abs)
printfn "except             : %A" ([ 1..5 ] |> List.except [ 2; 4 ])
// distinct preserves FIRST occurrence order; Set.ofList sorts and dedupes
printfn "Set.ofList         : %A  (sorted)" ([ 3; 1; 2; 1 ] |> Set.ofList |> Set.toList)
printfn "List.distinct      : %A  (original order)" ([ 3; 1; 2; 1 ] |> List.distinct)

printfn "\n--- unfold: the general generator ---"
let collatz n =
    n |> List.unfold (fun x ->
        if x = 0 then None
        elif x = 1 then Some (1, 0)
        elif x % 2 = 0 then Some (x, x / 2)
        else Some (x, 3 * x + 1))
printfn "collatz 6          : %A" (collatz 6)

printfn "\n--- init / replicate / indexed ---"
printfn "init 5 (i*i)       : %A" (List.init 5 (fun i -> i * i))
printfn "replicate 3 'x'    : %A" (List.replicate 3 "x")
printfn "indexed            : %A" ([ "a"; "b" ] |> List.indexed)
