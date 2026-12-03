// Composition idioms, and every pitfall from references/pitfalls.md
// demonstrated so you can see the surprising value with your own eyes.
//   dotnet fsi 03-idioms-and-pitfalls.fsx
//
// Expect one compiler warning: FS0026 "This rule will never be matched".
// That warning IS pitfall 10 — a lowercase name in a pattern binds instead of
// comparing, making the next rule unreachable. Do not "fix" it.

open System

// =================== IDIOMS ===================

printfn "============ IDIOMS ============"

printfn "\n--- habit 2: one pass, one function ---"
let xs = [ 1..10 ]
let p x = x % 3 = 0
let f x = x * x

printfn "  filter |> map   -> choose   : %A" (xs |> List.choose (fun x -> if p x then Some (f x) else None))
printfn "  map |> sum      -> sumBy    : %d" (xs |> List.sumBy f)
printfn "  map |> concat   -> collect  : %A" ([ 1; 2 ] |> List.collect (fun n -> [ n; n * 10 ]))
printfn "  tryFind |> map  -> tryPick  : %A" (xs |> List.tryPick (fun x -> if p x then Some (f x) else None))
printfn "  length = 0      -> isEmpty  : %b" (List.isEmpty xs)
printfn "  rev |> head     -> last     : %d" (List.last xs)
printfn "  tryFind+add     -> change   : %A"
    (Map.empty |> Map.change "k" (function Some n -> Some (n + 1) | None -> Some 1) |> Map.toList)

printfn "\n--- partial application: configuration first, subject last ---"
let clamp lo hi x = max lo (min hi x)
let toByte = clamp 0 255
let toPercent = clamp 0.0 100.0
printfn "  clamp 0 255 300 : %d" (toByte 300)
printfn "  clamp 0. 100. -5: %.1f" (toPercent -5.0)

// Subject-last is what makes a function pipeable
let replace (target: string) (replacement: string) (s: string) = s.Replace(target, replacement)
let slugify = (fun (s: string) -> s.ToLowerInvariant()) >> replace " " "-" >> replace "_" "-"
printfn "  slugify         : %s" (slugify "Hello Big_World")

printfn "\n--- >> names a transformation; |> applies one now ---"
printfn "  composed over a list: %A" ([ "A B"; "C_D" ] |> List.map slugify)

printfn "\n--- tap: debug a pipeline without taking it apart ---"
let tap g x = g x; x
let answer =
    [ 1..5 ]
    |> List.map ((*) 2)
    |> tap (printfn "    after map: %A")
    |> List.filter (fun x -> x > 4)
    |> tap (printfn "    after filter: %A")
    |> List.sum
printfn "  result          : %d" answer

printfn "\n--- ||> splats a tuple into a curried function ---"
printfn "  fold via ||>    : %A" ((Map.empty, [ "a", 1; "b", 2 ]) ||> List.fold (fun m (k, v) -> Map.add k v m) |> Map.toList)

printfn "\n--- threading state: fold / mapFold / scan / unfold ---"
printfn "  fold   (one result)      : %A" ([ 1; 5; 3 ] |> List.fold (fun (s, mx) x -> s + x, max mx x) (0, Int32.MinValue))
printfn "  mapFold(coll + result)   : %A" ([ "a"; "b"; "c" ] |> List.mapFold (fun i s -> (i, s), i + 1) 1)
printfn "  scan   (intermediates)   : %A" ([ 1; 2; 3 ] |> List.scan (+) 0)
printfn "  unfold (generate)        : %A" (Seq.unfold (fun x -> if x > 100 then None else Some (x, x * 2)) 1 |> Seq.toList)

printfn "\n--- active patterns compose where if/elif cannot ---"
let (|Int|_|) (s: string) = match Int32.TryParse s with true, v -> Some v | _ -> None
let (|Blank|_|) (s: string) = if String.IsNullOrWhiteSpace s then Some () else None
let (|Prefixed|_|) (prefix: string) (s: string) =
    if s.StartsWith(prefix, StringComparison.Ordinal) then Some (s.Substring prefix.Length) else None

let classify line =
    match line with
    | Blank -> "blank"
    | Prefixed "#" rest -> sprintf "comment:%s" rest
    | Prefixed "+" (Int n) -> sprintf "increment:%d" n
    | Int n -> sprintf "literal:%d" n
    | other -> sprintf "unknown:%s" other
for line in [ "  "; "# note"; "+5"; "42"; "junk" ] do printfn "  %-8s -> %s" line (classify line)

printfn "\n--- local mutation is fine when it cannot escape ---"
let groupAdjacent (input: 'a[]) =
    let out = ResizeArray()
    let mutable current = ResizeArray()
    for x in input do
        if current.Count > 0 && x <> current[current.Count - 1] then
            out.Add (current.ToArray())
            current <- ResizeArray()
        current.Add x
    if current.Count > 0 then out.Add (current.ToArray())
    out.ToArray()                      // frozen on the way out
printfn "  groupAdjacent   : %A" (groupAdjacent [| 1; 1; 2; 3; 3; 3 |])

// =================== PITFALLS ===================

printfn "\n\n============ PITFALLS ============"

printfn "\n--- 1. sum is CHECKED, + is not ---"
printfn "  Int32.MaxValue + 1   = %d (silent wrap)" (Int32.MaxValue + 1)
try [ Int32.MaxValue; 1 ] |> List.sum |> ignore
with :? OverflowException -> printfn "  List.sum             -> OverflowException"
printfn "  List.sumBy int64     = %d (fix)" ([ Int32.MaxValue; 1 ] |> List.sumBy int64)

printfn "\n--- 2. conversions truncate; round is banker's ---"
printfn "  int -3.7             = %d  (not -4)" (int -3.7)
printfn "  round 2.5 / 3.5      = %.1f / %.1f  (to even)" (round 2.5) (round 3.5)
printfn "  AwayFromZero 2.5     = %.1f  (fix)" (Math.Round(2.5, MidpointRounding.AwayFromZero))
printfn "  byte 300             = %d  (wraps)" (byte 300)
printfn "  -7 %% 3               = %d  (dividend's sign)" (-7 % 3)
printfn "  ((a%%n)+n)%%n          = %d  (fix)" (((-7 % 3) + 3) % 3)

printfn "\n--- 3. float money and NaN ---"
printfn "  0.1*3 float          = %.17f" (0.1 * 3.0)
printfn "  0.1*3 decimal        = %M  (fix)" (0.1m * 3m)
printfn "  nan = nan            = %b" (Double.NaN = Double.NaN)
printfn "  compare nan nan      = %d  <- inconsistent with =" (compare Double.NaN Double.NaN)
printfn "  Set of two nans      = %d element" (Set.ofList [ Double.NaN; Double.NaN ] |> Set.count)

printfn "\n--- 4. Map.ofList drops duplicate keys SILENTLY ---"
let pairs = [ 1, "first"; 2, "other"; 1, "LAST-WINS" ]
let m = Map.ofList pairs
printfn "  %d pairs -> %d entries; key 1 = %s" pairs.Length (Map.count m) m[1]
printfn "  detect first         : %A" (pairs |> List.countBy fst |> List.filter (fun (_, n) -> n > 1))
printfn "  lossless via groupBy : %A" (pairs |> List.groupBy fst |> Map.ofList |> Map.toList)

printfn "\n--- 5. Set.map can shrink; Set.ofList reorders ---"
printfn "  set [1;-1] Set.map abs = %A (2 -> 1)" (set [ 1; -1 ] |> Set.map abs |> Set.toList)
printfn "  Set.ofList [3;1;2]     = %A (sorted!)" ([ 3; 1; 2 ] |> Set.ofList |> Set.toList)
printfn "  List.distinct [3;1;2]  = %A (order kept)" ([ 3; 1; 2 ] |> List.distinct)

printfn "\n--- 6. take throws, truncate does not; zip throws on mismatch ---"
try List.take 5 [ 1; 2 ] |> ignore with :? InvalidOperationException -> printfn "  List.take 5 [1;2]   -> InvalidOperationException"
printfn "  List.truncate 5     -> %A  (fix)" (List.truncate 5 [ 1; 2 ])
try List.zip [ 1 ] [ "a"; "b" ] |> ignore with :? ArgumentException -> printfn "  List.zip mismatched -> ArgumentException"

printfn "\n--- 7. seq: double enumeration ---"
let mutable calls = 0
let s = seq { for i in 1..5 -> (calls <- calls + 1; i) }
let len = Seq.length s
let sum = Seq.sum s
printfn "  length=%d sum=%d but source ran %d times (expected 5)" len sum calls
calls <- 0
let once = List.ofSeq s
printfn "  materialized once: length=%d sum=%d, source ran %d times"
    (List.length once) (List.sum once) calls

printfn "\n--- 8. seq over a mutable source sees later mutations ---"
let buf = ResizeArray [ 1; 2 ]
let view = buf |> Seq.map ((*) 10)
printfn "  before Add       : %A" (view |> Seq.toList)
buf.Add 3
printfn "  after Add 3      : %A  <- changed retroactively" (view |> Seq.toList)

printfn "\n--- 9. Seq.sortBy / groupBy BUFFER despite returning a seq ---"
let mutable touched = 0
let src = seq { for i in 1..5 -> (touched <- touched + 1; i) }
let sorted = Seq.sortBy id src
printfn "  after Seq.sortBy, touched = %d" touched
sorted |> Seq.truncate 1 |> Seq.toList |> ignore
printfn "  taking just 1 element touched = %d (whole source buffered)" touched

printfn "\n--- 10. a lowercase name in a pattern BINDS, it does not compare ---"
let threshold = 3
let classifyWrong n =
    match n with
    | threshold -> "equals threshold"     // matches EVERYTHING; shadows `threshold`
    | _ -> "other"                        // unreachable (compiler warns FS0026)
printfn "  wrong: classify 99  = %s   <- always matches!" (classifyWrong 99)

[<Literal>]
let Threshold = 3
let classifyRight n =
    match n with
    | Threshold -> "equals threshold"     // [<Literal>] + capital = real comparison
    | _ -> "other"
printfn "  right: classify 99  = %s" (classifyRight 99)
printfn "  right: classify 3   = %s" (classifyRight 3)

printfn "\n--- 11. Option argument-order look-alikes ---"
let opt = Some 5
printfn "  Option.defaultValue 0 opt  = %d  (default FIRST, pipes)" (opt |> Option.defaultValue 0)
printfn "  defaultArg opt 0           = %d  (option FIRST, no pipe)" (defaultArg opt 0)
printfn "  Option.orElse fb primary   = %A  (FALLBACK first)" (opt |> Option.orElse (Some 99))
printfn "  Option.forall p None       = %b  (vacuously true)" (Option.forall (fun x -> x > 0) None)
printfn "  Option.exists p None       = %b" (Option.exists (fun x -> x > 0) None)

printfn "\n--- 12. String module tolerates null; instance members do not ---"
printfn "  String.length null  = %d" (String.length null)
try (null: string).Length |> ignore with :? NullReferenceException -> printfn "  (null).Length       -> NullReferenceException"
try int "abc" |> ignore with :? FormatException -> printfn "  int \"abc\"           -> FormatException (conversions PARSE)"
printfn "  Int32.TryParse      -> %A  (fix)" (match Int32.TryParse "abc" with true, v -> Some v | _ -> None)

printfn "\n--- 13. arrays have STRUCTURAL equality in F# (unlike C#) ---"
printfn "  [|1;2|] = [|1;2|]   = %b" ([| 1; 2 |] = [| 1; 2 |])
printfn "  ReferenceEquals     = %b" (Object.ReferenceEquals([| 1 |], [| 1 |]))
let original = [| ResizeArray [ 1 ] |]
let shallow = Array.copy original
shallow[0].Add 2
printfn "  Array.copy is SHALLOW: original now %A" (original[0] |> List.ofSeq)

printfn "\n--- 14. two records sharing a field name ---"
printfn "  see the comment at the top of 01-recipes.fsx: a bare `x.Shared` lambda"
printfn "  resolves to the LAST-DECLARED record type, and FS0001 points at the"
printfn "  collection rather than the lambda. Annotate the parameter."

printfn "\n--- 15. value restriction ---"
printfn "  `let f = async { return failwith \"x\" }` is FS0030 (generic non-function value);"
printfn "  annotate it `: Async<int>` or make it a function."

printfn "\n--- 16. let mutable cannot be captured ---"
printfn "  a closure/async capturing `let mutable` is a compile error; use a ref cell:"
let cell = ref 0
let bump () = cell.Value <- cell.Value + 1          // captured fine
bump (); bump ()
printfn "  ref after 2 bumps   = %d" cell.Value

printfn "\n--- 17. %%A is reflection-based and slow ---"
let sw = Diagnostics.Stopwatch.StartNew()
for _ in 1..20_000 do sprintf "%A" (1, "a", [ 1; 2 ]) |> ignore
let aTime = sw.Elapsed.TotalMilliseconds
sw.Restart()
for _ in 1..20_000 do sprintf "%d %s" 1 "a" |> ignore
let sTime = sw.Elapsed.TotalMilliseconds
sw.Restart()
for _ in 1..20_000 do $"{1} {'a'}" |> ignore
let iTime = sw.Elapsed.TotalMilliseconds
printfn "  20k x sprintf \"%%A\"        : %6.1f ms" aTime
printfn "  20k x sprintf \"%%d %%s\"     : %6.1f ms" sTime
printfn "  20k x interpolation       : %6.1f ms" iTime
printfn "  -> never leave %%A in a hot path or a high-volume log"
