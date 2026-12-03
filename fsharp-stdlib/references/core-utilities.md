# Operators prelude, Lazy, refs, events, exceptions, reflection

## The `Operators` prelude

Auto-opened. Everything here is available with no `open`.

**Functions on values**

| Function | Signature | Note |
|:--|:--|:--|
| `id` | `'a -> 'a` | identity |
| `ignore` | `'a -> unit` | discard |
| `fst` / `snd` | `'a * 'b -> 'a` / `'b` | pairs only |
| `not` | `bool -> bool` | |
| `compare` | `'a -> 'a -> int` | structural |
| `max` / `min` | `'a -> 'a -> 'a` | structural |
| `hash` | `'a -> int` | structural hash |
| `sizeof<'T>` | `int` | |
| `typeof<'T>` / `typedefof<'T>` | `System.Type` | |
| `nameof` | `'a -> string` | compile-time name of a symbol `[F# 5]` |
| `nameof<'T>` | `string` | name of a type parameter |
| `box` / `unbox` / `tryUnbox` | `'a -> obj` / `obj -> 'a` / `obj -> 'a option` | |
| `string` | `'a -> string` | inlined conversion, invariant for primitives |
| `defaultArg` | `'a option -> 'a -> 'a` | for `?optional` parameters |
| `defaultValueArg` | `'a voption -> 'a -> 'a` | |
| `ref` | `'a -> 'a ref` | cell |
| `incr` / `decr` | `int ref -> unit` | |
| `lock` | `'lock -> (unit -> 'a) -> 'a` | monitor |
| `using` | `'T -> ('T -> 'a) -> 'a` when `'T :> IDisposable` | explicit `use` |
| `stdin` / `stdout` / `stderr` | the standard streams | |

**Builders and literal helpers (`ExtraTopLevelOperators`)**: `seq`, `set`, `dict`, `readOnlyDict`, `async`, `task`, `query`, `printf`-family, `array2D`, `double`/`single`/`int8`/`uint8`/…, `KeyValue` active pattern.

```fsharp
dict [1, "a"; 2, "b"]            // IDictionary (immutable view, throws on mutation)
readOnlyDict [1, "a"]            // IReadOnlyDictionary
set [1; 2; 3]                    // Set<int>
array2D [[1; 2]; [3; 4]]         // int[,]

// KeyValue destructures KeyValuePair in a pattern
for KeyValue (k, v) in someDictionary do printfn "%A=%A" k v
```

`nameof` is the right way to avoid stringly-typed names:

```fsharp
let validate (input: Request) =
    if input.Email = "" then Error (nameof input.Email + " is required") else Ok input
```

## `Lazy<'T>`

```fsharp
let expensive = lazy (printfn "computing"; 42)
expensive.Value          // prints, returns 42
expensive.Value          // returns 42, no print
expensive.IsValueCreated // true
Lazy.force expensive     // same as .Value
Lazy.CreateFromValue 42  // already-computed
```

- Memoized and thread-safe (`ExecutionAndPublication` by default).
- An exception during forcing is **cached and rethrown** on every subsequent access.
- Use for expensive module-level values, recursive-knot tying, and configuration read once.
- Don't use for anything with ordering-sensitive side effects.

## `ref` cells vs `mutable`

```fsharp
let mutable counter = 0          // preferred: stack/field, no allocation
counter <- counter + 1

let cell = ref 0                 // heap cell; needed when captured or passed
cell.Value <- cell.Value + 1
incr cell
let current = cell.Value         // `!cell` is REMOVED in modern F#
```

Rules:
- Default to `let mutable`.
- A `let mutable` **cannot be captured** by a closure or `async`/`task` body — the compiler rejects it. That is the real reason to use `ref`.
- `!` (deref) and `:=` (assign) are deprecated/removed; use `.Value` and `.Value <-`.
- `byref`/`&x` for in-place parameter passing; `[<Struct>]` + `inref`/`outref` on hot paths.
- For shared mutable state across threads use `System.Threading.Interlocked`, `lock`, or an immutable value swapped atomically — a `ref` is not thread-safe.

## Events and observables

```fsharp
open System

// Declaring an event on a type
type Clock() =
    let tick = Event<int>()
    [<CLIEvent>] member _.Tick = tick.Publish
    member _.Fire n = tick.Trigger n

// Event module (eager, push, no unsubscribe bookkeeping)
clock.Tick
|> Event.filter (fun n -> n % 2 = 0)
|> Event.map (fun n -> n * 10)
|> Event.add (printfn "even tick %d")

// Observable module (returns IDisposable subscriptions)
let sub =
    clock.Tick
    |> Observable.filter (fun n -> n > 5)
    |> Observable.subscribe (printfn "%d")
sub.Dispose()
```

| Module | Functions |
|:--|:--|
| `Event` | `add`, `map`, `filter`, `choose`, `partition`, `scan`, `merge`, `pairwise`, `split` |
| `Observable` | same set plus `subscribe` (which returns `IDisposable`) |

Prefer `Observable` — you can unsubscribe, which prevents the classic F# leak where `Event.add` pins an object forever. For anything beyond trivial, use `System.Reactive` or `IAsyncEnumerable`/`Channels` instead.

## Exceptions

**Raising**

| Function | Produces |
|:--|:--|
| `failwith "msg"` | `System.Exception` |
| `failwithf "fmt" …` | `System.Exception`, formatted |
| `invalidArg "name" "msg"` | `ArgumentException` |
| `nullArg "name"` | `ArgumentNullException` |
| `invalidOp "msg"` | `InvalidOperationException` |
| `raise ex` | the given exception |
| `reraise ()` | rethrows preserving the original stack — **only inside a `with` block** |
| `assert cond` | `AssertionFailure` in debug builds only |

**Declaring**

```fsharp
exception ParseFailure of line: int * message: string

try
    raise (ParseFailure (3, "bad token"))
with
| ParseFailure (line, msg) -> printfn "line %d: %s" line msg
| :? System.IO.IOException as ex when ex.Message.Contains "disk" -> ()
| ex -> reraise ()
```

- `exception Foo of …` creates a DU-like exception usable directly in patterns; `:?` is for existing .NET types.
- `when` guards work on exception patterns.
- `try … finally` and `use` compose with `async`/`task`.
- F# has **no checked exceptions and no `try`-expression value in all positions** — `try…with` is an expression, but both branches must unify.

**Policy:** exceptions for bugs and genuinely exceptional I/O; `Result` for expected failures. Convert at the boundary:

```fsharp
let tryRead path =
    try Ok (System.IO.File.ReadAllText path)
    with
    | :? System.IO.FileNotFoundException -> Error (NotFound path)
    | :? System.UnauthorizedAccessException -> Error (Denied path)
```

## `Unchecked` and unsafe corners

```fsharp
Unchecked.defaultof<'T>       // null for refs, zero-init for structs — avoid in domain code
Unchecked.compare a b
Unchecked.equals a b
Unchecked.hash a
Unchecked.nonNull x           // assert non-null under nullable reference types [F# 9]
Unchecked.withNull x          // unconstrained nullable generic interop [F# 11]
```

`Unchecked.defaultof` is legitimate in three places: array pre-allocation, struct initialization, and reflection-driven code. Anywhere else it reintroduces `null` into a language designed to exclude it.

`NativePtr` (needs `--nowarn:9`) and `NativeInterop` exist for pinning and pointer work; `Span<'T>`/`Memory<'T>` from .NET are the modern, safer choice and work in F# with the usual restriction that they cannot cross `async`/`task` suspension points.

## Reflection over F# types

```fsharp
open Microsoft.FSharp.Reflection

FSharpType.IsRecord typeof<Person>
FSharpType.GetRecordFields typeof<Person>          // PropertyInfo[]
FSharpType.IsUnion typeof<Shape>
FSharpType.GetUnionCases typeof<Shape>             // UnionCaseInfo[]
FSharpType.IsTuple, IsFunction, GetTupleElements

FSharpValue.MakeRecord (typeof<Person>, [| box "x"; box 1 |])
FSharpValue.GetRecordFields person                 // obj[]
FSharpValue.GetUnionFields (value, typeof<Shape>)  // UnionCaseInfo * obj[]
FSharpValue.PreComputeRecordConstructor t          // cache these — reflection is slow
```

Use `PreCompute*` variants whenever the type is known once and used many times (serializers). Reflection is incompatible with Native AOT / `--reflectionfree`; F# 11 generates `ToString` for records and unions in that mode so `%A`-style output survives.

`[F# 9]` DU `.Is*` properties remove most need for reflection-based case checks:

```fsharp
contact.IsEmail        // auto-generated per DU case
```

## Quotations (meta-programming)

```fsharp
open Microsoft.FSharp.Quotations

let q = <@ 1 + 2 @>                      // Expr<int>
let untyped : Expr = <@@ 1 + 2 @@>
[<ReflectedDefinition>]                   // capture a function's body as a quotation
let f x = x + 1
```

Pattern-match with `Patterns`/`DerivedPatterns` (`SpecificCall`, `Lambda`, `Let`, `Call`, `PropertyGet`, …). Used by LINQ providers, Fable-style translators, and `WebSharper`. For compiler-level AST work use FCS and `SynExpr` instead — see [fsharp-coding/references/ast.md](../../fsharp-coding/references/ast.md).

## Attributes worth knowing

| Attribute | Effect |
|:--|:--|
| `[<AutoOpen>]` | module opened by referencing the namespace |
| `[<RequireQualifiedAccess>]` | forces `Module.Case` — use on DUs with generic names (`Error`, `Add`) |
| `[<Struct>]` | value-type record/DU/option |
| `[<Measure>]` | unit of measure |
| `[<Literal>]` | compile-time constant, usable in patterns and attributes |
| `[<EntryPoint>]` | `main` for an executable |
| `[<CustomEquality>]` / `[<CustomComparison>]` / `[<ReferenceEquality>]` / `[<NoEquality>]` / `[<NoComparison>]` | control structural behaviour |
| `[<StructuredFormatDisplay("…{Prop}…")>]` | customise `%A` output |
| `[<Obsolete>]` | deprecation warning |
| `[<InlineIfLambda>]` | inline a lambda argument of an `inline` function `[F# 6]` |
| `[<OptimizeClosureIfNotInlined>]` | adapt a curried callback once `[Core 11]` |
| `[<TailCall>]` | warn if a recursive call isn't a tail call `[F# 8]` |
| `[<GeneralizableValue>]` | mark a value as generalizable despite value restriction |
| `[<CLIMutable>]` | emit setters on a record for serializers |
| `[<AllowNullLiteral>]` | permit `null` for an F# class (interop) |
| `[<AllowOverloadOnReturnType>]` | overloads distinguished by return type `[Core 11]` |

`[<Literal>]` constants are essential for pattern matching against named values:

```fsharp
[<Literal>]
let MaxRetries = 3

match n with
| MaxRetries -> "at limit"       // without [<Literal>] this BINDS instead of comparing
| _ -> "below"
```

That shadowing bug — a lowercase or non-literal identifier in a pattern binding rather than comparing — is one of the most common F# mistakes. Capitalized `[<Literal>]` names avoid it.

## Pitfalls

- `ignore` on a `Task` discards the continuation and swallows failures; use `|> Task.ignore<'T>` and still await, or `:> Task`.
- `lock` takes a *reference* object; locking on a value type boxes a fresh object every call and locks nothing.
- `Event.add` has no unsubscribe — long-lived publishers leak subscribers. Use `Observable.subscribe` and dispose.
- `Unchecked.defaultof<'T>` on a record gives you `null` typed as a record — it will blow up far from the cause.
- `failwith` loses structure; `failwithf "%A"` is slow. Define an exception type or return `Result`.
- `reraise ()` outside a `with` block is a compile error; `raise ex` inside one resets the stack trace.
- `typeof<'T>` inside a non-`inline` generic function gives the *erased* parameter at the call site correctly, but `typeof<'T>` in an `inline` SRTP function may surprise — prefer explicit `Type` arguments for serializers.
- `string null` is `""` for strings, but `string (null: obj)` is also `""` — don't use it to detect null.
