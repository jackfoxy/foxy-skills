// Recipes on a realistic dataset: grouping, joining, diffing, windows,
// batching, parsing, memoization, trees, sorting.
//   dotnet fsi 01-recipes.fsx

open System
open System.Globalization
open System.Collections.Generic

// ---------- data ----------

// NOTE: both records declare a `CustomerId` field. F# resolves a bare `x.CustomerId`
// to the LAST-DECLARED record type with that label, so lambdas over `Order` need an
// explicit annotation below. Shared field names are a real source of FS0001.
type Order = { Id: int; CustomerId: int; Region: string; Total: decimal; At: DateTime }
type Customer = { CustomerId: int; Name: string; Tier: string }

let orders =
    [ { Id = 1; CustomerId = 10; Region = "West"; Total = 120m; At = DateTime(2026, 1, 3) }
      { Id = 2; CustomerId = 11; Region = "West"; Total =  80m; At = DateTime(2026, 1, 17) }
      { Id = 3; CustomerId = 10; Region = "East"; Total = 240m; At = DateTime(2026, 2, 2) }
      { Id = 4; CustomerId = 12; Region = "East"; Total =  15m; At = DateTime(2026, 2, 11) }
      { Id = 5; CustomerId = 11; Region = "North";Total = 310m; At = DateTime(2026, 3, 5) }
      { Id = 6; CustomerId = 99; Region = "West"; Total =  50m; At = DateTime(2026, 3, 9) } ]

let customers =
    [ { CustomerId = 10; Name = "ada";  Tier = "gold" }
      { CustomerId = 11; Name = "bo";   Tier = "silver" }
      { CustomerId = 12; Name = "cy";   Tier = "bronze" } ]

// ---------- counting and grouping ----------

printfn "--- counting and grouping ---"
printfn "orders per region   : %A" (orders |> List.countBy (fun o -> o.Region) |> Map.ofList |> Map.toList)

// Frequency via Map.change — no intermediate tuples
let freqByChange keyOf xs =
    xs |> List.fold (fun m x ->
        m |> Map.change (keyOf x) (function Some n -> Some (n + 1) | None -> Some 1)) Map.empty
printfn "same via Map.change : %A" (orders |> freqByChange (fun o -> o.Region) |> Map.toList)

// Group then aggregate in one step
let revenueByRegion =
    orders
    |> List.groupBy (fun o -> o.Region)
    |> List.map (fun (r, os) -> r, os |> List.sumBy (fun o -> o.Total))
    |> Map.ofList
printfn "revenue by region   : %A" (Map.toList revenueByRegion)

// Multi-level grouping
let byRegionThenMonth =
    orders
    |> List.groupBy (fun o -> o.Region)
    |> List.map (fun (r, os) -> r, os |> List.groupBy (fun o -> o.At.Month) |> Map.ofList)
    |> Map.ofList
printfn "West months         : %A" (byRegionThenMonth["West"] |> Map.keys |> List.ofSeq)

// Count matches without two passes
let countWhere p xs = xs |> List.sumBy (fun x -> if p x then 1 else 0)
printfn "orders over 100     : %d" (orders |> countWhere (fun o -> o.Total > 100m))

printfn "\n--- top N ---"
printfn "top 2 regions       : %A"
    (orders |> List.countBy (fun o -> o.Region) |> List.sortByDescending snd |> List.truncate 2)

// ---------- indexing and joining ----------

printfn "\n--- indexing: detect duplicates BEFORE Map.ofList ---"
let indexBy keyOf rows =
    let dupes = rows |> List.countBy keyOf |> List.filter (fun (_, n) -> n > 1)
    if not dupes.IsEmpty then Error (dupes |> List.map fst)
    else Ok (rows |> List.map (fun r -> keyOf r, r) |> Map.ofList)

printfn "index customers     : %A" (indexBy (fun c -> c.CustomerId) customers |> Result.map Map.count)
printfn "index orders by cust: %A  <- duplicates rejected" (indexBy (fun (o: Order) -> o.CustomerId) orders |> Result.mapError id)

printfn "\n--- joins ---"
let customerIndex = customers |> List.map (fun c -> c.CustomerId, c) |> Map.ofList

// Inner join: orders that have a known customer
let inner =
    orders
    |> List.choose (fun (o: Order) ->
        customerIndex |> Map.tryFind o.CustomerId |> Option.map (fun c -> c.Name, o.Total))
printfn "inner join          : %A" inner

// Left outer join: every order, customer optional
let leftOuter =
    orders
    |> List.map (fun (o: Order) ->
        o.Id, (customerIndex |> Map.tryFind o.CustomerId |> Option.map (fun c -> c.Name) |> Option.defaultValue "<unknown>"))
printfn "left outer join     : %A" leftOuter

// Aggregate across the join
let revenueByTier =
    orders
    |> List.choose (fun (o: Order) -> customerIndex |> Map.tryFind o.CustomerId |> Option.map (fun c -> c.Tier, o.Total))
    |> List.groupBy fst
    |> List.map (fun (tier, rows) -> tier, rows |> List.sumBy snd)
    |> Map.ofList
printfn "revenue by tier     : %A" (Map.toList revenueByTier)

// ---------- diffing ----------

printfn "\n--- diffing two keyed snapshots ---"
type Change<'K,'V> = Added of 'K * 'V | Removed of 'K * 'V | Modified of 'K * 'V * 'V

let diff (before: Map<'K,'V>) (after: Map<'K,'V>) =
    let bk = before |> Map.keys |> Set.ofSeq
    let ak = after |> Map.keys |> Set.ofSeq
    [ for k in Set.difference ak bk -> Added (k, after[k])
      for k in Set.difference bk ak -> Removed (k, before[k])
      for k in Set.intersect bk ak do
          if before[k] <> after[k] then yield Modified (k, before[k], after[k]) ]

let before = Map.ofList [ "a", 1; "b", 2; "c", 3 ]
let after = Map.ofList [ "b", 2; "c", 30; "d", 4 ]
for change in diff before after do printfn "  %A" change

// ---------- windows and running values ----------

printfn "\n--- windows and running values ---"
let totals = orders |> List.sortBy (fun o -> o.At) |> List.map (fun o -> o.Total)
printfn "totals              : %A" totals
printfn "running total       : %A" (totals |> List.scan (+) 0m |> List.tail)
printfn "deltas              : %A" (totals |> List.pairwise |> List.map (fun (a, b) -> b - a))
printfn "moving avg (3)      : %A" (totals |> List.windowed 3 |> List.map List.average)
printfn "cumulative max      : %A" (totals |> List.scan max 0m |> List.tail)

// Runs of equal adjacent values
let runs xs =
    xs
    |> List.fold (fun acc x ->
        match acc with
        | (y, n) :: rest when y = x -> (y, n + 1) :: rest
        | _ -> (x, 1) :: acc) []
    |> List.rev
printfn "runs                : %A" (runs [ 1; 1; 2; 2; 2; 3; 1 ])

// ---------- batching ----------

printfn "\n--- batching ---"
let ids = [ 1..11 ]
printfn "chunkBySize 4       : %A" (ids |> List.chunkBySize 4)
printfn "splitInto 4         : %A" (ids |> List.splitInto 4)

// Paginated source as a lazy sequence (unfold + concat)
let fakeFetch cursor =
    let page = [ cursor .. min (cursor + 2) 7 ]
    page, (if cursor + 3 > 7 then None else Some (cursor + 3))
let allItems =
    Seq.unfold (fun cursor ->
        match cursor with
        | None -> None
        | Some c -> let page, next = fakeFetch c in Some (page, next)) (Some 1)
    |> Seq.concat
printfn "paginated (lazy)    : %A" (allItems |> Seq.toList)

// ---------- parsing ----------

printfn "\n--- parsing with TryParse active patterns ---"
let (|Int|_|) (s: string) =
    match Int32.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture) with
    | true, v -> Some v | _ -> None
let (|Dec|_|) (s: string) =
    match Decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture) with
    | true, v -> Some v | _ -> None
let (|Date|_|) (s: string) =
    match DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal) with
    | true, v -> Some v | _ -> None

type RowError = WrongFieldCount of int | BadField of string * string

let parseRow (line: string) =
    match line.Split ',' with
    | [| id; cust; region; total; at |] ->
        match id, cust, total, at with
        | Int i, Int c, Dec t, Date d ->
            Ok { Id = i; CustomerId = c; Region = region; Total = t; At = d }
        | _, _, bad, _ when (match bad with Dec _ -> false | _ -> true) -> Error (BadField ("total", bad))
        | bad, _, _, _ -> Error (BadField ("id", bad))
    | fields -> Error (WrongFieldCount fields.Length)

let csv =
    [ "7,10,West,99.50,2026-04-01"
      "8,11,East,oops,2026-04-02"
      "9,12,North"
      "x,12,North,1.00,2026-04-03" ]

let parsed = csv |> List.map parseRow
let ok = parsed |> List.choose (function Ok v -> Some v | _ -> None)
let bad = parsed |> List.choose (function Error e -> Some e | _ -> None)
printfn "parsed ok           : %d" ok.Length
for e in bad do printfn "  rejected: %A" e

printfn "\nkey=value config:"
let config =
    "# comment\nhost = localhost\nport=8080\n\nbad-line"
    |> fun t -> t.Split '\n'
    |> Array.map (fun l -> l.Trim())
    |> Array.filter (fun l -> l <> "" && not (l.StartsWith "#"))
    |> Array.choose (fun l -> match l.Split('=', 2) with [| k; v |] -> Some (k.Trim(), v.Trim()) | _ -> None)
    |> Map.ofArray
printfn "  %A" (Map.toList config)

// ---------- memoization ----------

printfn "\n--- memoization ---"
let mutable computeCalls = 0
let slowSquare x = computeCalls <- computeCalls + 1; x * x

let memoize f =
    let cache = Dictionary<_, _>()
    fun x ->
        match cache.TryGetValue x with
        | true, v -> v
        | _ -> let v = f x in cache[x] <- v; v

let fastSquare = memoize slowSquare
let results = [ 2; 3; 2; 3; 2 ] |> List.map fastSquare
printfn "results             : %A" results
printfn "underlying calls    : %d  (5 lookups, 2 computations)" computeCalls

// Recursive memoization ties the knot through the cache
let fib =
    let cache = Dictionary<int, int64>()
    let rec go n =
        if n < 2 then int64 n
        else
            match cache.TryGetValue n with
            | true, v -> v
            | _ -> let v = go (n - 1) + go (n - 2) in cache[n] <- v; v
    go
printfn "fib 70 (memoized)   : %d" (fib 70)

// Lazy for a single expensive value
let expensiveConfig = lazy (printfn "  (loading config once)"; Map.ofList [ ("k", "v") ])
expensiveConfig.Value |> ignore
expensiveConfig.Value |> ignore
printfn "lazy forced twice, computed once"

// ---------- trees ----------

printfn "\n--- building a tree from flat parent-pointer rows ---"
type Node = { NodeId: int; ParentId: int option; Label: string }
type Tree = { Node: Node; Children: Tree list }

let rows =
    [ { NodeId = 1; ParentId = None;   Label = "root" }
      { NodeId = 2; ParentId = Some 1; Label = "a" }
      { NodeId = 3; ParentId = Some 1; Label = "b" }
      { NodeId = 4; ParentId = Some 2; Label = "a1" }
      { NodeId = 5; ParentId = Some 2; Label = "a2" }
      { NodeId = 6; ParentId = Some 5; Label = "a2x" } ]

let buildForest rows =
    let byParent = rows |> List.groupBy (fun r -> r.ParentId) |> Map.ofList
    let rec build node =
        { Node = node
          Children =
            byParent |> Map.tryFind (Some node.NodeId) |> Option.defaultValue [] |> List.map build }
    byParent |> Map.tryFind None |> Option.defaultValue [] |> List.map build

let forest = buildForest rows
let rec render indent tree =
    printfn "%s%s" (String.replicate indent "  ") tree.Node.Label
    tree.Children |> List.iter (render (indent + 1))
forest |> List.iter (render 1)

let rec flatten tree = tree.Node :: (tree.Children |> List.collect flatten)
let rec depth tree = 1 + (tree.Children |> List.map depth |> function [] -> 0 | ds -> List.max ds)
printfn "flattened           : %A" (forest |> List.collect flatten |> List.map (fun n -> n.Label))
printfn "depth               : %d" (forest |> List.map depth |> List.max)

// Breadth-first without recursion (safe for deep trees)
let bfs roots =
    let q = Queue<Tree>(roots: Tree seq)
    seq { while q.Count > 0 do
            let t = q.Dequeue()
            yield t.Node
            for c in t.Children do q.Enqueue c }
printfn "bfs order           : %A" (bfs forest |> Seq.map (fun n -> n.Label) |> Seq.toList)

// ---------- sorting ----------

printfn "\n--- sorting ---"
printfn "by tuple key        : %A"
    (orders |> List.sortBy (fun o -> o.Region, o.Total) |> List.map (fun o -> o.Region, o.Total))

printfn "region ↑, total ↓   : %A"
    (orders
     |> List.sortWith (fun a b -> match compare a.Region b.Region with 0 -> compare b.Total a.Total | c -> c)
     |> List.map (fun o -> o.Region, o.Total))

// Decorate-sort-undecorate when the key is expensive
let mutable keyCalls = 0
let expensiveKey o = keyCalls <- keyCalls + 1; o.Total * 2m
let dsu = orders |> List.map (fun o -> expensiveKey o, o) |> List.sortBy fst |> List.map snd
printfn "DSU key calls       : %d  (once per element, not per comparison)" keyCalls

// Natural sort: file2 before file10
let naturalKey (s: string) =
    s
    |> Seq.fold (fun acc c ->
        match acc, Char.IsDigit c with
        | Choice2Of2 n :: rest, true -> Choice2Of2 (n * 10 + int c - int '0') :: rest
        | acc, true -> Choice2Of2 (int c - int '0') :: acc
        | acc, false -> Choice1Of2 c :: acc) []
    |> List.rev
let files = [ "file10"; "file2"; "file1"; "file20" ]
printfn "lexicographic       : %A" (files |> List.sort)
printfn "natural             : %A" (files |> List.sortBy naturalKey)

// ---------- dates ----------

printfn "\n--- dates ---"
printfn "by month            : %A"
    (orders |> List.groupBy (fun o -> o.At.Year, o.At.Month) |> List.map (fun (k, v) -> k, v.Length))
let dateRange (start: DateTime) (finish: DateTime) =
    Seq.initInfinite (fun i -> start.AddDays (float i)) |> Seq.takeWhile (fun d -> d <= finish)
printfn "date range          : %A"
    (dateRange (DateTime(2026, 1, 1)) (DateTime(2026, 1, 5)) |> Seq.map (fun d -> d.Day) |> Seq.toList)
