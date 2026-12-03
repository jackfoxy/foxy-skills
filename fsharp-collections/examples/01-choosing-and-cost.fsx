// Picking a collection, and measuring why it matters.
//   dotnet fsi 01-choosing-and-cost.fsx

open System.Diagnostics

let time label f =
    System.GC.Collect()
    let before = System.GC.GetTotalAllocatedBytes true
    let sw = Stopwatch.StartNew()
    let r = f ()
    sw.Stop()
    let allocKb = (System.GC.GetTotalAllocatedBytes true - before) / 1024L
    printfn "  %-34s %7.1f ms  %8d KB  -> %A" label sw.Elapsed.TotalMilliseconds allocKb r
    r

printfn "--- indexing: list is O(n), array is O(1) ---"
let n = 20_000
let asList = [ 1..n ]
let asArray = [| 1..n |]

time "List.item in a loop (O(n^2))" (fun () ->
    let mutable acc = 0
    for i in 0 .. n - 1 do acc <- acc + List.item i asList
    acc) |> ignore

time "Array index in a loop (O(n))" (fun () ->
    let mutable acc = 0
    for i in 0 .. n - 1 do acc <- acc + asArray[i]
    acc) |> ignore

printfn "\n--- accumulation: append vs prepend vs ResizeArray ---"
let m = 20_000

time "acc @ [x]  (O(n^2))" (fun () ->
    let mutable acc = []
    for i in 1..m do acc <- acc @ [ i ]
    List.length acc) |> ignore

time "x :: acc then List.rev (O(n))" (fun () ->
    let mutable acc = []
    for i in 1..m do acc <- i :: acc
    List.length (List.rev acc)) |> ignore

time "ResizeArray.Add then ToArray" (fun () ->
    let acc = ResizeArray()
    for i in 1..m do acc.Add i
    acc.ToArray().Length) |> ignore

time "List.init (library)" (fun () -> List.init m id |> List.length) |> ignore

printfn "\n--- length: O(1) vs O(n) ---"
let big = [ 1..200_000 ]
let bigArr = [| 1..200_000 |]
time "List.length x100" (fun () -> Seq.init 100 (fun _ -> List.length big) |> Seq.last) |> ignore
time "Array.length x100" (fun () -> Seq.init 100 (fun _ -> Array.length bigArr) |> Seq.last) |> ignore
time "List.isEmpty x100" (fun () -> Seq.init 100 (fun _ -> List.isEmpty big) |> Seq.last) |> ignore

printfn "\n--- membership: repeated contains vs a Set/HashSet built once ---"
let haystack = [ 1..5_000 ]
let needles = [ 1..2_000 ]

time "List.contains per needle" (fun () ->
    needles |> List.filter (fun x -> List.contains x haystack) |> List.length) |> ignore

time "Set built once" (fun () ->
    let s = Set.ofList haystack
    needles |> List.filter (fun x -> Set.contains x s) |> List.length) |> ignore

time "HashSet built once" (fun () ->
    let s = System.Collections.Generic.HashSet haystack
    needles |> List.filter s.Contains |> List.length) |> ignore

printfn "\n--- eager intermediates vs seq fusion vs a raw loop ---"
let data = Array.init 2_000_000 id
let f x = x * 2
let p x = x % 3 = 0

// NB: sumBy int64, because `Array.sum` on int is CHECKED and overflows here (see below).
time "Array.map |> filter |> sum" (fun () -> data |> Array.map f |> Array.filter p |> Array.sumBy int64) |> ignore
time "Seq.map |> filter |> sum  (fused)" (fun () -> data |> Seq.map f |> Seq.filter p |> Seq.sumBy int64) |> ignore
time "indexed for loop" (fun () ->
    let mutable acc = 0L
    for i in 0 .. data.Length - 1 do
        let y = f data[i]
        if p y then acc <- acc + int64 y
    acc) |> ignore

printfn "\n--- VERIFIED: `sum` is CHECKED, plain `+` is not ---"
printfn "  System.Int32.MaxValue + 1          = %d  (wraps)" (System.Int32.MaxValue + 1)
try [ System.Int32.MaxValue; 1 ] |> List.sum |> printfn "  List.sum = %d"
with :? System.OverflowException -> printfn "  List.sum [Int32.MaxValue; 1]       -> OverflowException"
printfn "  List.sumBy int64 (safe)            = %d" ([ System.Int32.MaxValue; 1 ] |> List.sumBy int64)

printfn "\n--- but on SMALL data, seq overhead loses ---"
let small = Array.init 50 id
time "Array (50 elems, x20000)" (fun () ->
    let mutable last = 0
    for _ in 1..20_000 do last <- small |> Array.map f |> Array.filter p |> Array.sum
    last) |> ignore
time "Seq  (50 elems, x20000)" (fun () ->
    let mutable last = 0
    for _ in 1..20_000 do last <- small |> Seq.map f |> Seq.filter p |> Seq.sum
    last) |> ignore

printfn "\n--- short-circuiting: exists stops, filter|>length does not ---"
let huge = Seq.initInfinite id
time "Seq.exists (= 10)" (fun () -> huge |> Seq.exists ((=) 10)) |> ignore
time "Seq.tryFind (> 1_000_000)" (fun () -> huge |> Seq.tryFind (fun x -> x > 1_000_000)) |> ignore
// huge |> Seq.filter p |> Seq.length   // would never terminate

printfn "\n--- Map (persistent, ordered) vs Dictionary (fast) ---"
let keys = Array.init 200_000 id

time "Map.ofSeq then 200k tryFind" (fun () ->
    let m = keys |> Seq.map (fun k -> k, k * 2) |> Map.ofSeq
    keys |> Array.sumBy (fun k -> match Map.tryFind k m with Some v -> int64 v | None -> 0L)) |> ignore

time "Dictionary then 200k TryGet" (fun () ->
    let d = System.Collections.Generic.Dictionary()
    for k in keys do d[k] <- k * 2
    keys |> Array.sumBy (fun k -> match d.TryGetValue k with true, v -> int64 v | _ -> 0L)) |> ignore

printfn "\n--- struct vs reference elements: layout and allocation ---"
type RefPoint = { X: float; Y: float }
[<Struct>] type StructPoint = { SX: float; SY: float }

time "reference record array (1M)" (fun () ->
    let a = Array.init 1_000_000 (fun i -> { X = float i; Y = float i })
    a |> Array.sumBy (fun p -> p.X)) |> ignore

time "struct record array (1M)" (fun () ->
    let a = Array.init 1_000_000 (fun i -> { SX = float i; SY = float i })
    a |> Array.sumBy (fun p -> p.SX)) |> ignore

printfn "\nNumbers vary by machine; the ORDERS OF MAGNITUDE are the point."
