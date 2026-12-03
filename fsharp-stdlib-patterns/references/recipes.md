# Recipes

Concrete solutions using only FSharp.Core and the BCL. Every snippet is in the idiomatic argument order so it pipes.

## Counting and grouping

```fsharp
// Frequency table
let freq xs = xs |> Seq.countBy id |> Map.ofSeq

// Frequency by projection
let byLength words = words |> Seq.countBy String.length |> Map.ofSeq

// Frequency via Map.change — one traversal per item, no intermediate tuples
let freq' xs =
    xs |> Seq.fold (fun m x ->
        m |> Map.change x (function Some n -> Some (n + 1) | None -> Some 1)) Map.empty

// Top N by count
let topN n xs =
    xs |> Seq.countBy id |> Seq.sortByDescending snd |> Seq.truncate n |> Seq.toList

// Group into buckets
let bucket keyOf xs = xs |> Seq.groupBy keyOf |> Map.ofSeq

// Group, then aggregate each group in one step
let revenueByRegion sales =
    sales
    |> List.groupBy (fun s -> s.Region)
    |> List.map (fun (region, rows) -> region, rows |> List.sumBy revenue)
    |> Map.ofList

// Multi-level grouping
let byRegionThenRep sales =
    sales
    |> List.groupBy (fun s -> s.Region)
    |> List.map (fun (r, rows) -> r, rows |> List.groupBy (fun s -> s.Rep) |> Map.ofList)
    |> Map.ofList

// Count only matches without two passes
let countWhere p xs = xs |> Seq.sumBy (fun x -> if p x then 1 else 0)
```

## Indexing and joining

```fsharp
// Index records by key — ALWAYS check for duplicates first; Map.ofList loses them silently
let indexBy keyOf rows =
    let dupes = rows |> List.countBy keyOf |> List.filter (fun (_, n) -> n > 1)
    if not dupes.IsEmpty then Error (sprintf "duplicate keys: %A" (dupes |> List.map fst))
    else Ok (rows |> List.map (fun r -> keyOf r, r) |> Map.ofList)

// Lossless index when duplicates are legitimate
let indexAllBy keyOf rows = rows |> List.groupBy keyOf |> Map.ofList

// Inner join: index the smaller side, choose over the larger
let innerJoin leftKey rightKey combine lefts rights =
    let index = rights |> List.groupBy rightKey |> Map.ofList
    lefts
    |> List.collect (fun l ->
        match Map.tryFind (leftKey l) index with
        | Some matches -> matches |> List.map (combine l)
        | None -> [])

// Left outer join
let leftJoin leftKey rightKey combine lefts rights =
    let index = rights |> List.map (fun r -> rightKey r, r) |> Map.ofList
    lefts |> List.map (fun l -> combine l (Map.tryFind (leftKey l) index))

// Lookup with a default, repeatedly: build the map once
let lookupOr fallback m key = m |> Map.tryFind key |> Option.defaultValue fallback
```

## Diffing

```fsharp
type Change<'K,'V> =
    | Added of 'K * 'V
    | Removed of 'K * 'V
    | Modified of 'K * before: 'V * after: 'V

/// Diff two keyed maps. Set algebra on keys, then compare values.
let diff (before: Map<'K,'V>) (after: Map<'K,'V>) =
    let beforeKeys = before |> Map.keys |> Set.ofSeq
    let afterKeys = after |> Map.keys |> Set.ofSeq
    [ for k in Set.difference afterKeys beforeKeys -> Added (k, after[k])
      for k in Set.difference beforeKeys afterKeys -> Removed (k, before[k])
      for k in Set.intersect beforeKeys afterKeys do
          if before[k] <> after[k] then yield Modified (k, before[k], after[k]) ]

// Set-level diff when you only care about membership
let addedItems before after = Set.difference (Set.ofSeq after) (Set.ofSeq before)
```

## Windows and running values

```fsharp
// Running total
let runningTotal xs = xs |> List.scan (+) 0 |> List.tail      // drop the seed

// Moving average over a window of n
let movingAverage n xs =
    xs |> Seq.windowed n |> Seq.map (Array.average) |> Seq.toList

// Deltas between consecutive values
let deltas xs = xs |> List.pairwise |> List.map (fun (a, b) -> b - a)

// Detect runs of equal adjacent values
let runs xs =
    xs
    |> List.fold (fun acc x ->
        match acc with
        | (y, n) :: rest when y = x -> (y, n + 1) :: rest
        | _ -> (x, 1) :: acc) []
    |> List.rev

// Cumulative max
let cumulativeMax xs = xs |> List.scan max System.Int32.MinValue |> List.tail
```

## Batching and streaming

```fsharp
open System.IO

// Stream a large file without loading it — ReadLines is lazy, ReadAllLines is not
let countMatching pattern path =
    File.ReadLines path
    |> Seq.filter (fun line -> line.Contains pattern)
    |> Seq.length

// Transform a huge CSV line-by-line with constant memory
let transformFile input output =
    let lines = File.ReadLines input |> Seq.map transformLine
    File.WriteAllLines(output, lines)        // enumerates lazily as it writes

// Batch for an API that accepts N at a time
let batched size items = items |> Seq.chunkBySize size

// Batch + bounded concurrency
let sendAll items =
    async {
        let! results =
            items
            |> Seq.chunkBySize 100
            |> Seq.map sendBatch
            |> fun batches -> Async.Parallel(batches, maxDegreeOfParallelism = 4)
        return Array.concat results
    }

// Paginated API as a lazy sequence
let allPages fetchPage =
    Seq.unfold (fun cursor ->
        match cursor with
        | None -> None
        | Some c ->
            let items, next = fetchPage c
            Some (items, next)) (Some None)
    |> Seq.concat
```

## Parsing

```fsharp
open System
open System.Globalization

// Reusable TryParse active patterns, invariant culture
let (|Int|_|) (s: string) =
    match Int32.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture) with
    | true, v -> Some v | _ -> None

let (|Decimal|_|) (s: string) =
    match Decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture) with
    | true, v -> Some v | _ -> None

let (|Date|_|) (s: string) =
    match DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal) with
    | true, v -> Some v | _ -> None

let (|Bool|_|) (s: string) =
    match Boolean.TryParse s with true, v -> Some v | _ -> None

// Parse a CSV row into a domain record, collecting a typed error
type RowError = WrongFieldCount of int | BadField of name: string * value: string

let parseRow (line: string) =
    match line.Split ',' with
    | [| name; Int qty; Decimal price; Date on |] ->
        Ok { Name = name; Qty = qty; Price = price; On = on }
    | [| _; qty; _; _ |] when (match qty with Int _ -> false | _ -> true) ->
        Error (BadField ("qty", qty))
    | fields -> Error (WrongFieldCount fields.Length)

// Parse a whole file, separating successes from failures
let parseFile path =
    File.ReadLines path
    |> Seq.skip 1                                   // header
    |> Seq.mapi (fun i line -> i + 2, parseRow line)
    |> Seq.toList
    |> List.partition (snd >> Result.isOk)
    |> fun (oks, errs) ->
        oks |> List.choose (snd >> Result.toOption),
        errs |> List.map (fun (lineNo, r) -> lineNo, r)

// Key=value config text
let parseConfig (text: string) =
    text.Split '\n'
    |> Array.map (fun l -> l.Trim())
    |> Array.filter (fun l -> l <> "" && not (l.StartsWith "#"))
    |> Array.choose (fun l ->
        match l.Split('=', 2) with
        | [| k; v |] -> Some (k.Trim(), v.Trim())
        | _ -> None)
    |> Map.ofArray
```

## Memoization

```fsharp
open System.Collections.Generic

/// Memoize a single-argument function. NOT thread-safe.
let memoize f =
    let cache = Dictionary<_, _>()
    fun x ->
        match cache.TryGetValue x with
        | true, v -> v
        | _ ->
            let v = f x
            cache[x] <- v
            v

/// Thread-safe variant
let memoizeSafe f =
    let cache = ConcurrentDictionary<_, _>()
    fun x -> cache.GetOrAdd(x, fun k -> f k)

// Memoizing a RECURSIVE function needs the knot tied through the cache
let rec fib =
    let cache = Dictionary<int, int64>()
    fun n ->
        if n < 2 then int64 n
        else
            match cache.TryGetValue n with
            | true, v -> v
            | _ ->
                let v = fib (n - 1) + fib (n - 2)
                cache[n] <- v
                v

// Single expensive value: Lazy, memoized and thread-safe by construction
let config = lazy (loadConfigFromDisk ())
config.Value
```

Caveats: the key type must be hashable and the function pure; an unbounded cache is a leak (use `MemoryCache` or an LRU for long-lived processes); and memoizing on a mutable key type is a bug waiting to happen.

## Retry and resilience

```fsharp
open System

/// Retry with exponential backoff, returning the last error.
let retryAsync maxAttempts (operation: unit -> Async<Result<'T, 'E>>) =
    let rec attempt n =
        async {
            match! operation () with
            | Ok v -> return Ok v
            | Error e when n >= maxAttempts -> return Error e
            | Error _ ->
                do! Async.Sleep (int (Math.Pow(2.0, float n) * 100.0))
                return! attempt (n + 1)
        }
    attempt 1

/// Wrap an exception-throwing async into a Result at the boundary
let tryAsync work =
    async {
        try
            let! v = work
            return Ok v
        with
        | :? OperationCanceledException -> return reraise ()   // never swallow cancellation
        | ex -> return Error ex
    }

/// Timeout an async
let withTimeout ms work =
    async {
        let! child = Async.StartChild(work, ms)
        try
            let! v = child
            return Some v
        with :? TimeoutException -> return None
    }

/// First successful result from several sources
let firstSuccess sources =
    sources |> Seq.map (fun s -> async { return! tryGet s }) |> Async.Choice
```

Never retry non-idempotent operations blindly, and never retry a cancellation.

## Trees and recursion

```fsharp
type Node = { Id: int; ParentId: int option; Name: string }
type Tree = { Node: Node; Children: Tree list }

/// Build a forest from flat parent-pointer rows. O(n log n), no quadratic scan.
let buildForest (rows: Node list) =
    let byParent =
        rows
        |> List.groupBy (fun r -> r.ParentId)
        |> Map.ofList
    let rec build node =
        { Node = node
          Children =
            byParent
            |> Map.tryFind (Some node.Id)
            |> Option.defaultValue []
            |> List.map build }
    byParent |> Map.tryFind None |> Option.defaultValue [] |> List.map build

/// Fold a tree (depth-first)
let rec foldTree f state tree =
    let state = f state tree.Node
    tree.Children |> List.fold (foldTree f) state

/// Flatten
let rec flatten tree = tree.Node :: (tree.Children |> List.collect flatten)

/// Depth
let rec depth tree =
    1 + (tree.Children |> List.map depth |> function [] -> 0 | ds -> List.max ds)

/// Breadth-first traversal without recursion (safe for deep trees)
let bfs roots =
    let queue = System.Collections.Generic.Queue roots
    seq {
        while queue.Count > 0 do
            let t = queue.Dequeue()
            yield t.Node
            for c in t.Children do queue.Enqueue c
    }
```

For deep structures prefer an explicit stack/queue over recursion — F# only guarantees tail-call elimination for tail positions, and `List.collect` over a deep tree is not one.

## Sorting

```fsharp
// Multi-key, all ascending: sort by a tuple
rows |> List.sortBy (fun r -> r.Region, r.Rep, r.Date)

// Mixed directions need sortWith
rows |> List.sortWith (fun a b ->
    match compare a.Region b.Region with
    | 0 -> compare b.Score a.Score            // descending
    | c -> c)

// Sort by a computed key expensively? Decorate-sort-undecorate
rows
|> List.map (fun r -> expensiveKey r, r)      // compute once per element
|> List.sortBy fst
|> List.map snd

// Case-insensitive / culture-aware sort
names |> List.sortWith (fun a b -> String.Compare(a, b, StringComparison.OrdinalIgnoreCase))

// Natural sort (file2 before file10)
let naturalKey (s: string) =
    s |> Seq.fold (fun acc c ->
        match acc, Char.IsDigit c with
        | (Choice2Of2 n) :: rest, true -> Choice2Of2 (n * 10 + int c - int '0') :: rest
        | acc, true -> Choice2Of2 (int c - int '0') :: acc
        | acc, false -> Choice1Of2 c :: acc) []
    |> List.rev
files |> List.sortBy naturalKey

// Stable sort matters: List.sortBy / Array.sortBy ARE stable;
// Array.sortInPlaceBy is NOT. Use the copying form when ties must keep order.
```

## Collection conversions done once

```fsharp
// Bad: converts in the middle of a pipeline
xs |> Seq.map f |> List.ofSeq |> List.filter p |> Array.ofList |> Array.sum

// Good: one representation, one conversion at the end
xs |> Seq.map f |> Seq.filter p |> Seq.sum

// Good: build mutably, freeze once
let result =
    let acc = ResizeArray()
    for x in source do
        if p x then acc.Add (f x)
    acc.ToArray()
```

## Working with dates and time spans

```fsharp
open System

// Group by day/month from timestamps
rows |> List.groupBy (fun r -> r.At.Date)
rows |> List.groupBy (fun r -> r.At.Year, r.At.Month)

// Generate a date range
let dateRange (start: DateTime) (finish: DateTime) =
    Seq.initInfinite (fun i -> start.AddDays (float i))
    |> Seq.takeWhile (fun d -> d <= finish)

// Bucket into fixed intervals
let intoBuckets (interval: TimeSpan) (origin: DateTime) rows =
    rows
    |> List.groupBy (fun r ->
        let elapsed = r.At - origin
        origin.Add(TimeSpan.FromTicks(elapsed.Ticks / interval.Ticks * interval.Ticks)))

// Always store UTC; convert for display only
let now = DateTime.UtcNow
let display (tz: TimeZoneInfo) (utc: DateTime) = TimeZoneInfo.ConvertTimeFromUtc(utc, tz)
```

Prefer `DateTimeOffset` over `DateTime` when an instant crosses a boundary, and `DateOnly`/`TimeOnly` (modern .NET) when there is genuinely no time or no date.
