# Option, ValueOption, Result, Choice

## `'T option`

```fsharp
type 'T option = None | Some of 'T   // reference type, heap-allocated
```

### Full module surface

| Function | Signature |
|:--|:--|
| `bind` | `('T -> 'U option) -> 'T option -> 'U option` |
| `contains` | `'T -> 'T option -> bool` (equality) |
| `count` | `'T option -> int` (0 or 1) |
| `defaultValue` | `'T -> 'T option -> 'T` |
| `defaultWith` | `(unit -> 'T) -> 'T option -> 'T` |
| `exists` | `('T -> bool) -> 'T option -> bool` |
| `filter` | `('T -> bool) -> 'T option -> 'T option` |
| `flatten` | `'T option option -> 'T option` |
| `fold` | `('State -> 'T -> 'State) -> 'State -> 'T option -> 'State` |
| `foldBack` | `('T -> 'State -> 'State) -> 'T option -> 'State -> 'State` |
| `forall` | `('T -> bool) -> 'T option -> bool` (vacuously true for `None`) |
| `get` | `'T option -> 'T` — **throws** on `None` |
| `isNone` / `isSome` | `'T option -> bool` |
| `iter` | `('T -> unit) -> 'T option -> unit` |
| `map` | `('T -> 'U) -> 'T option -> 'U option` |
| `map2` | `('T1 -> 'T2 -> 'U) -> 'T1 option -> 'T2 option -> 'U option` |
| `map3` | `('T1 -> 'T2 -> 'T3 -> 'U) -> … -> 'U option` |
| `ofNullable` | `Nullable<'T> -> 'T option` |
| `ofObj` | `('T | null) -> 'T option` (reference types) |
| `ofValueOption` | `'T voption -> 'T option` |
| `orElse` | `'T option -> 'T option -> 'T option` — *fallback is first arg* |
| `orElseWith` | `(unit -> 'T option) -> 'T option -> 'T option` |
| `toArray` / `toList` | `'T option -> 'T array` / `'T list` |
| `toNullable` | `'T option -> Nullable<'T>` (value types) |
| `toObj` | `'T option -> ('T | null)` (reference types) |
| `toValueOption` | `'T option -> 'T voption` |

### Argument-order traps

```fsharp
// defaultValue: the DEFAULT comes first, the option last (so it pipes)
opt |> Option.defaultValue 0

// orElse: the FALLBACK comes first, the primary last
primary |> Option.orElse fallback     // primary wins if Some

// defaultWith is lazy in the default; defaultValue is not
cache |> Option.defaultWith (fun () -> expensiveCompute ())
```

`defaultArg` (from `Operators`) is the flipped sibling and does **not** pipe:

```fsharp
defaultArg opt 0        // option first — for optional parameters
```

Use `defaultArg` with `?param` optional arguments, `Option.defaultValue` in pipelines.

### Idioms

```fsharp
// Chain fallible steps
config
|> Option.bind (fun c -> c.Database)
|> Option.bind (fun d -> d.ConnectionString)
|> Option.defaultValue "memory://"

// Guard a value into an option
let positive n = Some n |> Option.filter (fun x -> x > 0)

// Combine two independent options
Option.map2 (+) (Some 1) (Some 2)      // Some 3
Option.map2 (+) (Some 1) None          // None

// Option as a 0-or-1 collection — collapses in collection pipelines
items |> List.choose tryParse          // better than map + filter + get
opt |> Option.toList |> List.append xs

// Effect only when present
opt |> Option.iter (printfn "found %A")
```

### `.NET` null boundary

```fsharp
open System

Environment.GetEnvironmentVariable "HOME" |> Option.ofObj      // string | null -> string option
Dictionary.TryGetValue                                          // use the tuple-return pattern instead:
match d.TryGetValue key with
| true, v  -> Some v
| false, _ -> None

// Nullable<'T> (value types)
(Nullable 5) |> Option.ofNullable        // Some 5
Nullable()   |> Option.ofNullable        // None
Some 5 |> Option.toNullable
```

Under F# 9+ nullable reference types (`<Nullable>enable</Nullable>`), annotate interop as `string | null` and convert immediately with `Option.ofObj`. Never let `null` travel into domain code.

## `'T voption` (ValueOption)

```fsharp
[<Struct>] type 'T voption = ValueNone | ValueSome of 'T
```

**Version warning (verified):** on **FSharp.Core 8.0.0.0 there is no `ValueOption` module at all**, and `Option.ofValueOption` / `Option.toValueOption` do not exist either — only the `voption` *type* with `ValueSome`/`ValueNone`, `.IsSome`, `.Value`. The combinators are a later addition. On an older pin, hand-roll them:

```fsharp
module VOption =
    let map f = function ValueSome v -> ValueSome (f v) | ValueNone -> ValueNone
    let defaultValue d = function ValueSome v -> v | ValueNone -> d
    let toOption = function ValueSome v -> Some v | ValueNone -> None
    let ofOption = function Some v -> ValueSome v | None -> ValueNone
```

On a current `FSharp.Core` the module mirrors `Option` (`ValueOption.map`, `.bind`, `.defaultValue`, …) plus `ofOption`/`toOption`, and `Option` gains `ofValueOption`/`toValueOption`. Use `voption` when:

- the option is created in a tight loop and would dominate allocation,
- it lives inside a `[<Struct>]` type or a hot struct DU,
- F# 10+: as an optional *parameter* representation via `[<Struct>] ?x`.

```fsharp
type X() =
    static member M([<Struct>] ?x: string) =     // [Core 10 / F# 10]
        match x with
        | ValueSome v -> v
        | ValueNone   -> "default"
```

Costs: no `null` representation sharing, worse inference ergonomics, and copying for large payloads. Default to `option`; reach for `voption` with a measurement in hand.

## `Result<'T,'TError>`

```fsharp
type Result<'T,'TError> = Ok of 'T | Error of 'TError
```

| Function | Signature |
|:--|:--|
| `bind` | `('T -> Result<'U,'E>) -> Result<'T,'E> -> Result<'U,'E>` |
| `map` | `('T -> 'U) -> Result<'T,'E> -> Result<'U,'E>` |
| `mapError` | `('E -> 'F) -> Result<'T,'E> -> Result<'T,'F>` |
| `defaultValue` | `'T -> Result<'T,'E> -> 'T` |
| `defaultWith` | `('E -> 'T) -> Result<'T,'E> -> 'T` — receives the error |
| `isOk` / `isError` | `Result<'T,'E> -> bool` |
| `contains` | `'T -> Result<'T,'E> -> bool` (equality) |
| `count` | `Result<'T,'E> -> int` |
| `exists` / `forall` | `('T -> bool) -> Result<'T,'E> -> bool` |
| `fold` | `('State -> 'T -> 'State) -> 'State -> Result<'T,'E> -> 'State` |
| `foldBack` | `('T -> 'State -> 'State) -> Result<'T,'E> -> 'State -> 'State` |
| `iter` | `('T -> unit) -> Result<'T,'E> -> unit` |
| `toArray` / `toList` | `Result<'T,'E> -> 'T array` / `'T list` |
| `toOption` | `Result<'T,'E> -> 'T option` |
| `toValueOption` | `Result<'T,'E> -> 'T voption` |

Note `Result.defaultWith` takes `'Error -> 'T` (unlike `Option.defaultWith`'s `unit -> 'T`) — the error is available to build the fallback.

There is **no** `Result.iterError`, `Result.ofOption`, `Result.either`, or `Result` computation expression in FSharp.Core. Write the two or three helpers you need, or take a dependency on FsToolkit.ErrorHandling.

```fsharp
module Result =
    let ofOption error = function Some v -> Ok v | None -> Error error
    let iterError f = function Ok _ -> () | Error e -> f e
    let either onOk onError = function Ok v -> onOk v | Error e -> onError e
    let apply f x =                                   // applicative, first error wins
        match f, x with
        | Ok g, Ok v -> Ok (g v)
        | Error e, _ | _, Error e -> Error e
```

### Designing `'Error`

```fsharp
// Good: closed, matchable, carries data
type LoadError =
    | NotFound of path: string
    | Denied   of path: string
    | Corrupt  of path: string * offset: int

// Bad: stringly-typed — callers cannot branch, and messages drift
type LoadError = string
```

Rule: `'Error` is a DU for anything a caller might branch on; a `string` only at the very edge where the value is about to be printed. Use `Result.mapError` to widen a narrow error into a caller's error type at module boundaries.

### Result pipelines without a CE

```fsharp
let loadAndParse path =
    path
    |> readFile                            // Result<string, LoadError>
    |> Result.mapError LoadFailed          // widen
    |> Result.bind parseConfig             // Result<Config, AppError>
    |> Result.map applyDefaults
```

A `result { }` builder (see [fsharp-stdlib-patterns](../../fsharp-stdlib-patterns/references/error-handling.md)) is worth it once a function has three or more dependent binds.

## `Choice<'T1,…,'Tn>`

```fsharp
type Choice<'T1,'T2> = Choice1Of2 of 'T1 | Choice2Of2 of 'T2     // up to 7 cases
```

A structural n-way union used by older APIs — notably `Async.Catch : Async<'T> -> Async<Choice<'T, exn>>`. It has **no module functions**. Prefer `Result` in new code and convert immediately:

```fsharp
let ofChoice = function Choice1Of2 v -> Ok v | Choice2Of2 e -> Error e
```

## Conversion matrix

| From → To | `option` | `voption` | `Result` | `Nullable` | `obj`/`null` | `list` |
|:--|:--|:--|:--|:--|:--|:--|
| `option` | — | `Option.toValueOption` † | *write `ofOption`* | `Option.toNullable` | `Option.toObj` | `Option.toList` |
| `voption` | `ValueOption.toOption` † | — | *hand-written* | `ValueOption.toNullable` † | `ValueOption.toObj` † | `ValueOption.toList` † |
| `Result` | `Result.toOption` | `Result.toValueOption` | — | — | — | `Result.toList` |
| `Nullable` | `Option.ofNullable` | `ValueOption.ofNullable` | — | — | — | — |
| `obj`/`null` | `Option.ofObj` | `ValueOption.ofObj` | — | — | — | — |

† Absent on FSharp.Core 8 — see the version warning above.

`Result.toOption` **discards the error** — only use it where the reason genuinely does not matter. (`Result.toOption`, `toValueOption`, `defaultValue`, `defaultWith`, `isOk`, `isError`, `contains`, `count`, `exists`, `forall`, `fold`, `foldBack`, `iter`, `toArray`, `toList` are all present on FSharp.Core 8 — verified.)

## Pitfalls

- `Option.get` and `.Value` throw; they are code smells outside of already-validated branches. Pattern-match or `defaultValue`.
- `Option.orElse fallback` *evaluates* `fallback` eagerly — use `orElseWith` if it is expensive.
- `Option.forall p None = true` and `Option.exists p None = false`. Check which one your guard wants.
- `Option.map` over a side-effecting function silently skips the effect on `None`; use `Option.iter` when the effect is the point.
- Nesting is contagious: `Some (Some 1)` usually means a missing `Option.flatten` or a `bind` written as `map`.
- `Result` is **not** short-circuiting in `map` chains across *independent* validations — it keeps only the first error. Use an applicative when you need all errors.
