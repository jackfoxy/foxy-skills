// Seq laziness: what runs when, double enumeration, cache, infinite sequences,
// and the mutation-visibility trap.
//   dotnet fsi 03-laziness.fsx

open System

printfn "--- building a seq runs NOTHING ---"
let noisy =
    seq {
        printfn "    produce 1"; yield 1
        printfn "    produce 2"; yield 2
        printfn "    produce 3"; yield 3
    }
printfn "  (seq built — notice nothing printed)"

let mapped = noisy |> Seq.map (fun x -> printfn "    map %d" x; x * 10)
printfn "  (map attached — still nothing)"

printfn "  first enumeration:"
printfn "  -> %A" (mapped |> Seq.toList)
printfn "  second enumeration RE-RUNS EVERYTHING:"
printfn "  -> %A" (mapped |> Seq.toList)

printfn "\n--- elements flow one at a time through all stages (fusion) ---"
seq { 1..3 }
|> Seq.map (fun x -> printfn "    stage1 %d" x; x)
|> Seq.filter (fun x -> printfn "    stage2 %d" x; x % 2 = 1)
|> Seq.iter (fun x -> printfn "    sink   %d" x)

printfn "\n--- double enumeration is the #1 seq bug ---"
let mutable calls = 0
let counted = seq { for i in 1..5 -> (calls <- calls + 1; i) }
let n = Seq.length counted              // enumeration 1
let total = Seq.sum counted             // enumeration 2
printfn "  length=%d sum=%d but the source ran %d times (expected 5)" n total calls

calls <- 0
let materialized = counted |> List.ofSeq // enumerate ONCE
printfn "  materialized: length=%d sum=%d, source ran %d times"
    (List.length materialized) (List.sum materialized) calls

printfn "\n--- Seq.cache: compute each element at most once, still lazily ---"
let expensive = seq { for i in 1..5 -> (printfn "    computing %d" i; i * i) }
let cached = Seq.cache expensive
printfn "  take 3:"
printfn "  -> %A" (cached |> Seq.take 3 |> Seq.toList)
printfn "  full pass (1..3 remembered, only 4..5 computed):"
printfn "  -> %A" (cached |> Seq.toList)
printfn "  third pass (nothing computed):"
printfn "  -> %A" (cached |> Seq.toList)

printfn "\n--- a seq over a MUTABLE source sees later mutations ---"
let acc = ResizeArray [ 1; 2; 3 ]
let view = acc |> Seq.map ((*) 2)
printfn "  before Add: %A" (view |> Seq.toList)
acc.Add 4
printfn "  after  Add: %A   <- 4 appeared retroactively" (view |> Seq.toList)
let frozen = acc |> Seq.map ((*) 2) |> List.ofSeq      // snapshot
acc.Add 5
printfn "  snapshot held: %A (source now has %d items)" frozen acc.Count

// Mutating a collection WHILE enumerating throws
let acc2 = ResizeArray [ 1; 2; 3 ]
try
    for x in acc2 do
        if x = 1 then acc2.Add 99
with :? InvalidOperationException -> printfn "  mutate-during-enumerate -> InvalidOperationException"

printfn "\n--- eager vs lazy, function by function ---"
let probe label (f: int seq -> obj) =
    let mutable touched = 0
    let src = seq { for i in 1..5 -> (touched <- touched + 1; i) }
    let result = f src
    printfn "  %-28s touched %d element(s) immediately%s"
        label touched (if touched = 0 then "  (LAZY)" else "  (EAGER)")
    result |> ignore

probe "Seq.map" (fun s -> box (Seq.map id s))
probe "Seq.filter" (fun s -> box (Seq.filter (fun _ -> true) s))
probe "Seq.take 2" (fun s -> box (Seq.take 2 s))
probe "Seq.distinct" (fun s -> box (Seq.distinct s))
probe "Seq.length" (fun s -> box (Seq.length s))
probe "Seq.sum" (fun s -> box (Seq.sum s))
probe "Seq.sortBy  (buffers!)" (fun s -> box (Seq.sortBy id s |> Seq.toList))
probe "Seq.groupBy (buffers!)" (fun s -> box (Seq.groupBy id s |> Seq.toList))
probe "Seq.isEmpty (pulls 1)" (fun s -> box (Seq.isEmpty s))
probe "Seq.exists  (short-circuits)" (fun s -> box (Seq.exists ((=) 1) s))

printfn "\n--- infinite sequences: always bound before consuming ---"
printfn "  initInfinite squares   : %A" (Seq.initInfinite (fun i -> i * i) |> Seq.take 6 |> Seq.toList)
let fibs = Seq.unfold (fun (a, b) -> Some (a, (b, a + b))) (0, 1)
printfn "  unfold fibonacci       : %A" (fibs |> Seq.take 10 |> Seq.toList)
printfn "  filter then take       : %A" (Seq.initInfinite id |> Seq.filter (fun n -> n % 7 = 0) |> Seq.take 5 |> Seq.toList)
printfn "  takeWhile              : %A" (fibs |> Seq.takeWhile (fun x -> x < 100) |> Seq.toList)
// Seq.length / Seq.sortBy / Seq.rev on an infinite seq would hang forever.

printfn "\n--- take throws LATE; truncate is the safe form ---"
let lazyTake = seq { 1..2 } |> Seq.take 5      // no exception yet!
printfn "  Seq.take 5 built fine (exception deferred to enumeration)"
try lazyTake |> Seq.toList |> ignore
with :? InvalidOperationException -> printfn "  ...enumerating it -> InvalidOperationException"
printfn "  Seq.truncate 5         : %A" (seq { 1..2 } |> Seq.truncate 5 |> Seq.toList)

printfn "\n--- seq expression features ---"
let composed =
    seq {
        yield 0
        yield! seq { 1..3 }                     // splice
        for x in 4..5 do
            if x % 2 = 0 then yield x
        for x in 6..7 -> x * 10                 // implicit yield
    }
printfn "  composed               : %A" (composed |> Seq.toList)

// Recursive sequence expression (elegant, but builds nested enumerators)
let rec countdown n = seq { if n > 0 then yield n; yield! countdown (n - 1) }
printfn "  recursive countdown    : %A" (countdown 5 |> Seq.toList)

printfn "\n--- disposal: `use` inside seq { } runs per enumeration ---"
let withResource =
    seq {
        use _guard = { new IDisposable with member _.Dispose() = printfn "    disposed" }
        yield 1
        yield 2
    }
printfn "  full enumeration:"
withResource |> Seq.toList |> ignore
printfn "  partial enumeration (take 1) still disposes:"
withResource |> Seq.take 1 |> Seq.toList |> ignore

printfn "\n--- Seq.readonly: hide a mutable backing store ---"
let backing = ResizeArray [ 1; 2; 3 ]
let exposed = Seq.readonly backing
printfn "  exposed as seq         : %A" (exposed |> Seq.toList)
printfn "  downcast to ResizeArray: %b" (exposed :? ResizeArray<int>)
