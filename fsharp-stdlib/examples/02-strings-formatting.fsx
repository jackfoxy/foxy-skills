// Strings, printf, interpolation, culture.
//   dotnet fsi 02-strings-formatting.fsx

open System
open System.Text
open System.Globalization

printfn "--- String module (all 12 functions) ---"
printfn "concat      %s" (String.concat ", " [ "a"; "b"; "c" ])
printfn "replicate   %s" (String.replicate 3 "ab")            // COUNT first
printfn "init        %s" (String.init 4 (fun i -> string (i * i)))
printfn "length      %d" (String.length "hello")
printfn "length null %d" (String.length null)                  // null-safe: 0
printfn "map         %s" ("abc" |> String.map Char.ToUpperInvariant)
printfn "mapi        %s" ("abc" |> String.mapi (fun i c -> if i % 2 = 0 then Char.ToUpperInvariant c else c))
printfn "filter      %s" ("a1b2c3" |> String.filter Char.IsLetter)
printfn "collect     %s" ("abc" |> String.collect (fun c -> string c + "."))
printfn "exists      %b" ("abc" |> String.exists Char.IsDigit)
printfn "forall      %b" ("abc" |> String.forall Char.IsLetter)
"ab" |> String.iter (printf "iter %c  ")
printfn ""
"ab" |> String.iteri (printf "iteri %d:%c  ")
printfn ""

// Everything else is System.String. A shim module makes it pipeable.
module String =
    let split (sep: char) (s: string) = s.Split sep
    let splitNoEmpty (sep: char) (s: string) = s.Split(sep, StringSplitOptions.RemoveEmptyEntries)
    let trim (s: string) = s.Trim()
    let toLowerInvariant (s: string) = s.ToLowerInvariant()
    let isEmpty (s: string) = String.IsNullOrEmpty s
    let isBlank (s: string) = String.IsNullOrWhiteSpace s
    let contains (sub: string) (s: string) = s.Contains(sub, StringComparison.Ordinal)
    let startsWith (p: string) (s: string) = s.StartsWith(p, StringComparison.Ordinal)
    let replace (a: string) (b: string) (s: string) = s.Replace(a, b)

printfn "\n--- shim module ---"
printfn "split        %A" ("a,b,,c" |> String.split ',')
printfn "splitNoEmpty %A" ("a,b,,c" |> String.splitNoEmpty ',')
printfn "pipeline     %A" ("  A, b ,, C  " |> String.trim |> String.splitNoEmpty ',' |> Array.map (String.trim >> String.toLowerInvariant))

printfn "\n--- printf specifiers ---"
printfn "%-10s|%5.2f|%A|%b|%c" "left" 3.14159 [ 1; 2 ] true 'x'
printfn "%05d %+d %x %X %o %B" 42 42 255 255 8 5
printfn "%e %g %M" 1234.5 1234.5 1.5m
printfn "literal percent: 100%%"
printfn "width from arg: %*d|" 6 42

// %A is structural and reflection-based: great for debugging, slow for logs
type Person = { Name: string; Tags: string list }
printfn "%%A  = %A" { Name = "ada"; Tags = [ "math"; "code" ] }
printfn "%%O  = %O" (DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc))

// A string variable can NOT be a format string:
//   let f = "%s" in printfn f "x"     // compile error
// Use interpolation or sprintf with a literal.

printfn "\n--- interpolation ---"
let name, n, price = "world", 3, 1234.5m
printfn "%s" $"hello {name}, {n} times"
printfn "%s" $"aligned:[{n,5}] [{name,-8}]"
printfn "%s" $"formatted: {price:F2}"                  // invariant culture
printfn "%s" $"typed holes: %d{n} and %s{name}"        // compile-time checked
printfn "%s" $"escaped braces: {{literal}}"
printfn "%s" $$"""raw with {single} braces, hole={{n}}"""

printfn "\n--- StringBuilder ---"
let sb = StringBuilder()
sb.Append("header").AppendLine() |> ignore
for i in 1..3 do
    Printf.bprintf sb "  row %d = %d\n" i (i * i)       // printf into a builder
printf "%s" (sb.ToString())

printfn "--- joining a sequence: String.concat beats a manual builder ---"
printfn "%s" ([ 1..5 ] |> List.map string |> String.concat " -> ")

printfn "\n--- culture: ordinal/invariant for logic, current only for display ---"
let de = CultureInfo "de-DE"
printfn "invariant parse  %f" (Double.Parse("1.5", CultureInfo.InvariantCulture))
printfn "de-DE parse      %f" (Double.Parse("1,5", de))
printfn "invariant fmt    %s" (price.ToString("F2", CultureInfo.InvariantCulture))
printfn "de-DE fmt        %s" (price.ToString("F2", de))
printfn "F# `string`      %s" (string 1.5)              // always invariant
printfn "ordinal equals   %b" ("ABC".Equals("abc", StringComparison.OrdinalIgnoreCase))
printfn "structural =     %b" ("abc" = "abc")           // ordinal

printfn "\n--- parsing ---"
let (|Int|_|) (s: string) =
    match Int32.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture) with
    | true, v -> Some v
    | _ -> None

let (|Float|_|) (s: string) =
    match Double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture) with
    | true, v -> Some v
    | _ -> None

for raw in [ "42"; "1e3"; "1,5"; "oops" ] do
    let what =
        match raw with
        | Int v -> sprintf "int %d" v
        | Float v -> sprintf "float %g" v
        | _ -> "unparseable"
    printfn "  %-6s -> %s" raw what

// F#'s conversion operators PARSE and THROW — they are not TryParse
printfn "int \"42\"        = %d" (int "42")
try int "oops" |> ignore with :? FormatException -> printfn "int \"oops\"      -> FormatException"
