# Strings and formatting

## The `String` module (FSharp.Core)

Twelve functions only — char-oriented, function-first, pipeable. Everything else comes from `System.String` instance methods.

| Function | Signature |
|:--|:--|
| `String.collect` | `(char -> string) -> string -> string` |
| `String.concat` | `string -> string seq -> string` (separator first) |
| `String.exists` | `(char -> bool) -> string -> bool` |
| `String.filter` | `(char -> bool) -> string -> string` |
| `String.forall` | `(char -> bool) -> string -> bool` |
| `String.init` | `int -> (int -> string) -> string` |
| `String.iter` | `(char -> unit) -> string -> unit` |
| `String.iteri` | `(int -> char -> unit) -> string -> unit` |
| `String.length` | `string -> int` (null-safe: `0`) |
| `String.map` | `(char -> char) -> string -> string` |
| `String.mapi` | `(int -> char -> char) -> string -> string` |
| `String.replicate` | `int -> string -> string` (count first) |

```fsharp
String.concat ", " ["a"; "b"; "c"]            // "a, b, c"
String.replicate 3 "ab"                       // "ababab"
String.init 3 (fun i -> string (i * i))       // "014"
"a1b2" |> String.filter System.Char.IsLetter  // "ab"
"abc"  |> String.collect (fun c -> string c + "-")  // "a-b-c-"
```

Note the module has **no** `split`, `trim`, `replace`, `startsWith`, `toLower`, `join`, `isEmpty`, `contains`, `padLeft`. Those are `System.String` members or `System.String` statics:

```fsharp
open System

"a,b,,c".Split(',')                                     // [|"a";"b";"";"c"|]
"a,b,,c".Split(',', StringSplitOptions.RemoveEmptyEntries)
"  x ".Trim()
"abc".Replace("b", "B")
String.IsNullOrWhiteSpace s
String.Join(", ", xs)                                   // same as String.concat
s.StartsWith("x", StringComparison.Ordinal)             // always pass a comparison
s.ToUpperInvariant()                                    // not ToUpper() in logic
```

A thin shim module is idiomatic when you want the pipeline form:

```fsharp
module String =
    let split (sep: char) (s: string) = s.Split sep
    let trim (s: string) = s.Trim()
    let toLowerInvariant (s: string) = s.ToLowerInvariant()
    let isEmpty (s: string) = String.IsNullOrEmpty s
    let contains (sub: string) (s: string) = s.Contains(sub, StringComparison.Ordinal)
```

Extending the built-in `String` module like this is accepted practice — later definitions shadow nothing, they add.

## `printf` family

| Function | Target |
|:--|:--|
| `printf` / `printfn` | stdout (`Console.Out`), `n` adds newline |
| `eprintf` / `eprintfn` | stderr |
| `sprintf` | returns a `string` |
| `fprintf` / `fprintfn` | a `TextWriter` |
| `bprintf` | a `StringBuilder` (from `Printf`) |
| `failwithf` | raises `Exception` with the formatted message |
| `kprintf` / `ksprintf` | continuation-passing variants (for custom loggers) |

Format strings are **type-checked at compile time** — the type is `Printf.TextWriterFormat<_>` / `StringFormat<_>`, not `string`. You cannot pass a runtime `string` where a format is expected; use `Printf.StringFormat` or interpolation.

### Specifiers

| Spec | Meaning |
|:--|:--|
| `%s` | `string` (calls nothing — must already be a string) |
| `%d` / `%i` | any basic integer type |
| `%u` | unsigned integer |
| `%x` / `%X` | lower/upper hex |
| `%o` / `%B` | octal / binary |
| `%f` | float, fixed (6 decimals default) |
| `%e` / `%E` | scientific |
| `%g` / `%G` | shorter of `%f`/`%e` |
| `%M` | `decimal` |
| `%b` | `bool` → `true`/`false` |
| `%c` | `char` |
| `%O` | any object via `.ToString()` |
| `%A` | **structural** F# formatting (records, DUs, lists, maps) |
| `%+A` | `%A` but also shows private/internal DU structure |
| `%a` | `(TextWriter -> 'T -> unit)` custom printer plus value |
| `%t` | `(TextWriter -> unit)` |
| `%%` | literal `%` |

Flags/width/precision: `%-10s` (left-align), `%+d` (sign), `%05d` (zero pad), `%.2f` (precision), `%*d` (width from an argument).

```fsharp
printfn "%-10s|%5.2f|%A" "name" 3.14159 [1; 2]     // "name      | 3.14|[1; 2]"
```

### `%A` — the debugging workhorse

```fsharp
type P = { Name: string; Tags: string list }
printfn "%A" { Name = "x"; Tags = ["a"; "b"] }      // { Name = "x"; Tags = ["a"; "b"] }
```

- Depth- and length-limited by default (long lists print `...`). Tune with `Printf.printf` alternatives or `%+A`.
- **Slow** — reflection-based. Never leave `%A` in a hot loop or high-volume log.
- Not stable output; don't parse it or assert on it in tests.

### `sprintf` cost

`sprintf` allocates and walks the format at runtime. In hot paths prefer interpolation (which compiles to `String.Concat` in many cases) or `StringBuilder`.

## Interpolated strings

```fsharp
let name, n = "world", 3
$"hello {name}, {n} times"
$"{n,5}"                      // .NET alignment
$"{price:F2}"                 // .NET format specifier — invariant culture [F# 11]
$"%d{n} and %s{name}"         // typed interpolation: compile-time checked
$$"""literal {not a hole} and {{n}}"""    // $$ raises the brace count
```

- **Typed holes** (`%d{…}`, `%s{…}`, `%A{…}`) get printf-style checking; plain `{…}` holes use `.ToString()`/`IFormattable`.
- `{{` and `}}` escape braces in `$"…"`.
- Triple-quoted interpolation `$"""…"""` avoids escaping quotes; `$$`/`$$$` changes how many braces start a hole — useful for JSON/CSS templates.
- `[F# 11]` .NET-format holes such as `{total:F2}` use **invariant** culture and box the value. For localized output pass an explicit culture through `String.Format`/`ToString(fmt, culture)`.

## `print` / `printn` `[Core 11]`

```fsharp
printn (report 12 145.50m elapsed)     // writes a value via `string`, appends newline
print "no newline"
```

They accept a value and convert with F#'s `string` conversion — no format-string layer, no reflection. Prefer them over `printfn "%s"` when you already hold a string, especially under Native AOT / `--reflectionfree`.

## `StringBuilder`

```fsharp
open System.Text
open Printf

let sb = StringBuilder()
sb.Append("a").Append(42).AppendLine() |> ignore
bprintf sb "%s=%d\n" "k" 1                 // printf into a builder
sb.ToString()
```

Use when concatenating in a loop or building more than a handful of fragments. For a fixed small number of pieces, `String.Concat`/interpolation is faster and clearer. For joining a sequence, `String.concat` beats a manual builder.

## Culture and comparison

Default to **ordinal/invariant** everywhere except user-facing display:

```fsharp
open System
open System.Globalization

s.Equals(t, StringComparison.OrdinalIgnoreCase)       // comparison
s.StartsWith(p, StringComparison.Ordinal)
s.ToUpperInvariant()                                  // normalization
Double.Parse(s, CultureInfo.InvariantCulture)         // parsing
n.ToString("F2", CultureInfo.InvariantCulture)        // serialization
n.ToString("C", CultureInfo.CurrentCulture)           // display only
```

F#'s `string x` and `sprintf "%f"` are invariant for primitives — that is a feature for round-tripping and a bug if you wanted localized output.

## Parsing

```fsharp
open System

// Tuple-return pattern on TryParse
match Int32.TryParse s with
| true, n  -> Some n
| false, _ -> None

// Active pattern, reusable
let (|Int|_|) (s: string) =
    match Int32.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture) with
    | true, n -> Some n
    | _ -> None

// F# conversion operators THROW — they are not TryParse
int "abc"        // FormatException
float "1e3"      // 1000.0
```

Always pass `NumberStyles` + `CultureInfo.InvariantCulture` for machine-readable input. `Double.TryParse` with current culture will read `"1,5"` as `15` in some locales.

## Pitfalls

- `String.length null = 0` (null-safe) but `(null: string).Length` throws. The module functions tolerate null; instance members don't.
- `String.concat` takes the **separator first**; `String.Join` takes it first too, but `String.replicate` takes the **count** first. Check argument order.
- `%s` does not convert — passing a non-string is a compile error; use `%O`, `%A`, or `string x`.
- A `string` variable cannot be used as a format string. `printfn s` fails; `printfn "%s" s` is correct.
- `sprintf "%A"` in logging is the most common silent performance regression in F# services.
- `s.Split(',')` returns an array including empty entries; add `StringSplitOptions.RemoveEmptyEntries` (and `TrimEntries` on modern .NET) deliberately.
- Comparing strings with `=` is ordinal and culture-independent — correct for keys, wrong for user-visible sorting (use `String.Compare(..., StringComparison.CurrentCulture)` or a `StringComparer`).
