// Numerics, operators, generic math, units of measure.
//   dotnet fsi 03-numerics-units.fsx

open System

printfn "--- conversions truncate, they do not round ---"
printfn "int 3.7      = %d" (int 3.7)          // 3
printfn "int -3.7     = %d" (int -3.7)         // -3  (toward zero, NOT floor)
printfn "floor -3.7   = %f" (floor -3.7)       // -4.0
printfn "round 2.5    = %f" (round 2.5)        // 2.0  banker's rounding
printfn "round 3.5    = %f" (round 3.5)        // 4.0
printfn "away 2.5     = %f" (Math.Round(2.5, MidpointRounding.AwayFromZero))
printfn "byte 300     = %d" (byte 300)         // 44 — wraps silently (unchecked)
printfn "char 65      = %c" (char 65)

printfn "\n--- integer division and remainder ---"
printfn "7 / 2        = %d" (7 / 2)            // 3
printfn "-7 / 2       = %d" (-7 / 2)           // -3, not -4
printfn "-7 %% 3       = %d" (-7 % 3)          // -1, sign of dividend
let modPositive a n = ((a % n) + n) % n
printfn "modPositive  = %d" (modPositive -7 3) // 2

printfn "\n--- powers ---"
printfn "2.0 ** 10.0  = %f" (2.0 ** 10.0)
printfn "pown 2 10    = %d" (pown 2 10)        // integer exponent, generic
printfn "pown 1.5 3   = %f" (pown 1.5 3)

printfn "\n--- float traps ---"
printfn "0.1 summed 10x = %.17f" (List.replicate 10 0.1 |> List.sum)
printfn "nan = nan      = %b" (Double.NaN = Double.NaN)            // false
printfn "compare nan nan= %d" (compare Double.NaN Double.NaN)      // 0 (!)
printfn "nan < 1.0      = %b" (Double.NaN < 1.0)                   // false
printfn "nan > 1.0      = %b" (Double.NaN > 1.0)                   // false
printfn "set of 2 nans  = %d" (Set.ofList [ Double.NaN; Double.NaN ] |> Set.count)  // 1
printfn "-0.0 = 0.0     = %b" (-0.0 = 0.0)
// Money: decimal, never float
printfn "0.1m*3 = %M (float: %.17f)" (0.1m * 3m) (0.1 * 3.0)

printfn "\n--- structural equality and comparison ---"
type Point = { X: int; Y: int }
printfn "records   = %b" ({ X = 1; Y = 2 } = { X = 1; Y = 2 })
printfn "arrays    = %b" ([| 1; 2 |] = [| 1; 2 |])            // true in F#, unlike C#
printfn "tuples    = %b" ((1, "a") = (1, "a"))
printfn "max tuple = %A" (max (1, "b") (1, "a"))
printfn "compare l = %d" (compare [ 1; 2; 3 ] [ 1; 2; 4 ])

printfn "\n--- checked arithmetic ---"
printfn "unchecked: %d" (Int32.MaxValue + 1)                   // wraps
// Scope the Checked operators to a small module — opening them globally makes
// every arithmetic op in the file throw on overflow.
module CheckedMath =
    open Microsoft.FSharp.Core.Operators.Checked
    let add (a: int) (b: int) = a + b

let checkedAdd a b =
    try Some (CheckedMath.add a b) with :? OverflowException -> None
printfn "checked:   %A" (checkedAdd Int32.MaxValue 1)
printfn "checked ok: %A" (checkedAdd 1 1)

printfn "\n--- generic math needs `inline` ---"
// Without inline this would be locked to int by first use.
let inline sumAll xs = Seq.fold (+) LanguagePrimitives.GenericZero xs
printfn "sum ints    = %d" (sumAll [ 1; 2; 3 ])
printfn "sum floats  = %f" (sumAll [ 1.5; 2.5 ])
printfn "sum decimal = %M" (sumAll [ 1.5m; 2.5m ])

let inline average xs =
    let mutable total = LanguagePrimitives.GenericZero
    let mutable count = 0
    for x in xs do
        total <- total + x
        count <- count + 1
    LanguagePrimitives.DivideByInt total count
printfn "avg floats  = %f" (average [ 1.0; 2.0; 4.0 ])
printfn "avg decimal = %M" (average [ 1.0m; 2.0m; 4.0m ])

// Explicit static member constraint
let inline addPair (a: ^T) (b: ^T) : ^T when ^T: (static member (+): ^T * ^T -> ^T) = a + b
printfn "addPair     = %d" (addPair 2 3)

printfn "\n--- units of measure (erased at runtime, zero cost) ---"
[<Measure>] type m
[<Measure>] type s
[<Measure>] type kg
[<Measure>] type N = kg m / s^2

let distance = 100.0<m>
let time = 9.58<s>
let speed = distance / time                        // float<m/s>
let accel = speed / time                           // float<m/s^2>
let mass = 70.0<kg>
let force : float<N> = mass * accel
printfn "speed  = %.3f m/s" (float speed)
printfn "accel  = %.3f m/s^2" (float accel)
printfn "force  = %.3f N" (float force)

// 1.0<m> + 1.0<s> would not compile. Conversions are explicit constants.
[<Measure>] type km
let kmPerM : float<km/m> = 0.001<km/m>
printfn "100 m  = %.3f km" (float (distance * kmPerM))

// Strip and attach at the boundary
let strip (x: float<m>) : float = float x
let attach (x: float) : float<m> = LanguagePrimitives.FloatWithMeasure x
printfn "roundtrip = %.1f" (float (attach (strip distance)))

// Units are great for non-physical tagging too
[<Measure>] type usd
[<Measure>] type rows
let price = 19.99m<usd>
let scanned = 1_500<rows>
printfn "price = %M usd over %d rows" (decimal price) (int scanned)

printfn "\n--- operator-shaped prelude ---"
printfn "pipe        %d" (5 |> (+) 1)
printfn "back-pipe   %A" (List.sum <| [ 1; 2; 3 ])
printfn "tuple pipe  %d" ((2, 3) ||> (+))
printfn "compose     %d" ((((+) 1) >> ((*) 2)) 5)       // (5+1)*2
printfn "bitwise     %d %d %d %d" (6 &&& 3) (6 ||| 3) (6 ^^^ 3) (1 <<< 4)
printfn "sign/abs    %d %d" (sign -5) (abs -5)

// Custom operator: first char sets precedence
let (<=>) a b = compare a b
printfn "custom <=>  %d" (3 <=> 5)
