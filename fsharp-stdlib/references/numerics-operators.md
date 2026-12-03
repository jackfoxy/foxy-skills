# Numerics, operators, and generic math

## Primitive numeric types and literal suffixes

| F# type | .NET | Suffix | Notes |
|:--|:--|:--|:--|
| `sbyte` | `SByte` | `y` | `-128y` |
| `byte` | `Byte` | `uy` | `255uy` |
| `int16` | `Int16` | `s` | `1s` |
| `uint16` | `UInt16` | `us` | |
| `int` / `int32` | `Int32` | none / `l` | default integer literal |
| `uint` / `uint32` | `UInt32` | `u` / `ul` | |
| `int64` | `Int64` | `L` | `1L` |
| `uint64` | `UInt64` | `UL` | |
| `nativeint` | `IntPtr` | `n` | |
| `unativeint` | `UIntPtr` | `un` | |
| `float` / `double` | `Double` | none / `.0` | default float literal |
| `float32` / `single` | `Single` | `f` | `1.0f` |
| `decimal` | `Decimal` | `M` or `m` | 128-bit, base-10 — money |
| `bigint` | `BigInteger` | `I` | `1000000000000I` |
| `char` | `Char` | `'a'` | UTF-16 code unit |

Other literal forms: `0x1F` hex, `0o17` octal, `0b1010` binary, `1_000_000` digit separators, `1e3`/`1.5e-3` exponents.

**Never use `float` for money** — use `decimal`, or integer minor units (`int64` cents), or `float<usd>` with units of measure if only ratios matter.

## Conversion operators

`int`, `float`, `float32`, `decimal`, `int64`, `byte`, `char`, `bigint`, … are *inlined conversion functions*, not casts:

```fsharp
int 3.7          // 3   — truncates toward zero
int -3.7         // -3  — truncates, does not floor
int "42"         // 42  — parses, THROWS on bad input
float 1          // 1.0
char 65          // 'A'
byte 300         // 44  — wraps silently (unchecked)
```

Key behaviours:
- **Truncation, not rounding.** Use `round`, `floor`, `ceil`, or `System.Math.Round(x, digits, MidpointRounding.…)` when you mean rounding. Note `round 2.5 = 2.0` (banker's rounding) — `round 3.5 = 4.0`.
- **Unchecked by default.** Overflow wraps. `open Microsoft.FSharp.Core.Operators.Checked` to get overflow exceptions in a scope.
- **On strings they parse and throw.** `int s` is `Int32.Parse` — prefer `Int32.TryParse` (see strings-formatting.md).
- They work on any type with the right `op_Explicit`, so they also convert custom types.

## Arithmetic, comparison, and bitwise operators

| Operator | Meaning |
|:--|:--|
| `+ - * /` | arithmetic; `/` on integers truncates |
| `%` | remainder (sign follows the dividend) |
| `**` | power — **`float` only**, use `pown` for integer exponents |
| `~-` | unary negation |
| `=` `<>` | structural equality / inequality |
| `< > <= >=` | structural comparison |
| `&&` `||` | short-circuiting boolean |
| `not` | boolean negation |
| `&&&` `|||` `^^^` | bitwise and / or / xor |
| `~~~` | bitwise complement |
| `<<<` `>>>` | shift left / right (arithmetic for signed) |

Numeric helpers from `Operators`: `abs`, `sign`, `max`, `min`, `compare`, `sqrt`, `exp`, `log`, `log10`, `sin`/`cos`/`tan` (+ `asin`/`acos`/`atan`/`atan2`), `sinh`/`cosh`/`tanh`, `floor`, `ceil`, `round`, `truncate`, `pown`, `infinity`, `nan`.

```fsharp
7 / 2            // 3   (integer division)
7.0 / 2.0        // 3.5
-7 % 3           // -1  (not 2)
2.0 ** 10.0      // 1024.0
pown 2 10        // 1024  (integer, generic)
sign -5          // -1
```

### Equality and comparison semantics

- **Structural** for records, DUs, tuples, lists, arrays, `Map`, `Set`, options.
- **Reference** for classes without custom equality.
- **No equality** for function types — a record containing a function cannot use `=`; add `[<CustomEquality>]`/`[<ReferenceEquality>]` or exclude the field.
- `nan` breaks the laws: `nan = nan` is `false`, `nan < 1.0` is `false`, `nan > 1.0` is `false`, **but** `compare nan nan = 0` and `Set.ofList [nan; nan]` has one element. Filter NaN before sorting or deduping floats.
- `-0.0 = 0.0` is `true` but `compare -0.0 0.0 = 0`; hashing agrees.
- Arrays compare structurally in F# (`[|1;2|] = [|1;2|]` is `true`) — unlike C#.
- Constrain generics explicitly when you rely on it: `when 'T : equality`, `when 'T : comparison`.

## Operator-shaped prelude functions

| Operator | Signature | Use |
|:--|:--|:--|
| `|>` | `'a -> ('a -> 'b) -> 'b` | forward pipe |
| `<|` | `('a -> 'b) -> 'a -> 'b` | backward pipe (avoids parens) |
| `||>` / `|||>` | tuple-splatting pipes | `(a, b) ||> f` |
| `>>` | `('a -> 'b) -> ('b -> 'c) -> 'a -> 'c` | forward composition |
| `<<` | `('b -> 'c) -> ('a -> 'b) -> 'a -> 'c` | backward composition |
| `@` | `'a list -> 'a list -> 'a list` | list append — O(n) on the left |
| `::` | `'a -> 'a list -> 'a list` | cons |
| `!` | — | **not** deref anymore; use `.Value` |
| `:=` | — | deprecated; use `.Value <-` |
| `^` | string concat (deprecated) | use `+` |

Defining your own: any sequence of `! % & * + - . / < = > ? @ ^ | ~` works; the **first character** determines precedence and arity. `let (<=>) a b = …` is infix; `let (!!) x = …` is prefix (must start with `!`, `~`, or `?`).

## `LanguagePrimitives` and generic math

The escape hatch for writing numeric code that is generic over the numeric type. Requires `inline`.

| Member | Purpose |
|:--|:--|
| `GenericZero` | `0` for any type with `get_Zero` or a literal zero |
| `GenericOne` | `1` likewise |
| `DivideByInt` | divide by an `int` generically (used by `average`) |
| `GenericComparer` / `GenericEqualityComparer` | the structural comparers as `IComparer`/`IEqualityComparer` |
| `GenericHash` / `GenericEquality` / `GenericComparison` | the structural operations as functions |
| `FastGenericComparer<'T>` | cached comparer, faster in loops |
| `Float32WithMeasure` / `FloatWithMeasure` / `Int32WithMeasure` / … | attach a unit of measure to a bare number |
| `EnumOfValue` / `EnumToValue` | enum ↔ underlying value |
| `PhysicalEquality` / `PhysicalHash` | reference identity |

```fsharp
let inline sum xs = Seq.fold (+) LanguagePrimitives.GenericZero xs

let inline average xs =
    let mutable total = LanguagePrimitives.GenericZero
    let mutable n = 0
    for x in xs do
        total <- total + x
        n <- n + 1
    LanguagePrimitives.DivideByInt total n

// Statically-resolved member constraint, written explicitly
let inline addAll (xs: ^T seq) : ^T when ^T : (static member (+) : ^T * ^T -> ^T) =
    Seq.reduce (+) xs
```

Rules for generic numeric code:
- The function **must** be `inline`; otherwise F# fixes the type at first use (`int` by default).
- Type parameters become statically-resolved (`^T`) and are solved per call site.
- Put these helpers in a leaf module — SRTP-heavy signatures leak into inferred types and slow compilation.
- `[F# 11]` extension members can satisfy SRTP constraints, so adapters can be added to existing types without wrappers.

## Units of measure

```fsharp
[<Measure>] type m
[<Measure>] type s
[<Measure>] type kg

let d = 100.0<m>
let t = 9.58<s>
let v = d / t                         // float<m/s>
let a = v / t                         // float<m/s^2>

// Derived units
[<Measure>] type N = kg m / s^2

// Conversions are explicit constants
[<Measure>] type km
let kmPerM : float<km/m> = 0.001<km/m>
let inKm = d * kmPerM                 // float<km>
```

- Measures are **erased at runtime** — zero cost, zero reflection.
- `1.0<m> + 1.0<s>` is a compile error; `1.0<m> * 1.0<s>` is `float<m s>`.
- Strip or attach units at the boundary: `float x` removes a measure; `LanguagePrimitives.FloatWithMeasure<m> raw` adds one.
- Works on `float`, `float32`, `decimal`, and all integer types.
- Also excellent for non-physical tagging: `<usd>`, `<pixels>`, `<rows>`, `<ms>`.

```fsharp
let strip (x: float<m>) : float = float x
let attach (x: float) : float<m> = LanguagePrimitives.FloatWithMeasure x
```

## Checked arithmetic and overflow

```fsharp
open Microsoft.FSharp.Core.Operators.Checked   // + - * and conversions now throw

let safe a b = a + b                           // OverflowException instead of wrapping
```

Scope it narrowly — opening it globally makes all arithmetic in the file checked. Alternatives: `System.Int32.MaxValue` guards, `bigint` for unbounded, `decimal` for exact base-10, or `Math.BigMul`/`Int32.CreateChecked` on modern .NET.

## Pitfalls

- `**` requires floats on **both** sides: `2 ** 3` fails, `2.0 ** 3.0` works, `pown 2 3` is the integer version.
- Integer `/` truncates toward zero; `-7 / 2 = -3`, not `-4`. Use `floor (float a / float b)` or `Math.DivRem`.
- `%` keeps the dividend's sign: `-1 % 3 = -1`. A positive modulus needs `((a % n) + n) % n`.
- `byte 300` silently wraps to `44`; conversions are unchecked unless you open `Checked`.
- **`List.sum`/`Array.sum`/`Seq.sum` are CHECKED even though `+` is not** (verified on FSharp.Core 8): `[Int32.MaxValue; 1] |> List.sum` throws `OverflowException`, while `Int32.MaxValue + 1` quietly wraps to `Int32.MinValue`. Summing `int` columns over large data needs `List.sumBy int64`.
- `round` is banker's rounding (`round 0.5 = 0.0`). `Math.Round(x, MidpointRounding.AwayFromZero)` for the schoolbook rule.
- `float` accumulation drifts: summing 0.1 ten times is not 1.0. Use `decimal`, Kahan summation, or integer minor units.
- A non-`inline` numeric helper gets locked to `int` by the value restriction/first use — add `inline` *and* a `GenericZero` if it must be generic.
- `max`/`min` are structural and work on tuples, strings, lists — `max (1,"b") (1,"a")` is `(1,"b")`. Convenient, occasionally surprising.
- Units of measure on `decimal` work, but many .NET math functions won't accept them; strip, compute, re-attach.
