# FSharp.Core / F# version timeline

Check the project's pin before using a gated API:

```xml
<PackageReference Update="FSharp.Core" Version="9.0.*" />
```

The compiler normally supplies `FSharp.Core` implicitly; an explicit `<PackageReference>` can pin you below the APIs below. `<LangVersion>` gates *language* features separately from library APIs.

## F# 11 / FSharp.Core 11 (.NET 11, 2026)

**Library**
- `Async.Await`, `Async.StartTaskImmediate`, `Async.RunSynchronouslyImmediate`, `Task.startAsyncImmediate` — cancellation-correct bridges that propagate the single underlying exception.
- Bounded concurrency: `Task.parallelLimit`, `Task.parallelDoLimit`, `Task.sequential`, `Task.sequentialDo`, `Async.parallelLimit`, `Async.parallelDoLimit`, `Async.sequentialDo`.
- Transformation helpers on `Async`/`Task`/`ValueTask`: `result`, `map`, `bind`, `ignore<'T>`, `catch` (→ `Result`), `catchWith`, `empty`, plus `Task.ofValueTask` / `ValueTask.ofTask`.
- `print` / `printn` — write a value through `string` with no format layer (Native-AOT friendly).
- `Array2D.create`/`init`/`rebase` on the zero-based allocation path; `map`/`mapi`/`copy` bounds-preserving.
- Shared empty arrays reused across operations (don't rely on reference identity of empty results).
- Selected `List`/`Array` functions inline their callbacks; `[<OptimizeClosureIfNotInlined>]` for your own inline helpers.
- `[<AllowOverloadOnReturnType>]`; `Unchecked.withNull`.
- New target framework `net10.0` alongside `netstandard2.0`/`2.1` (ValueTask helpers need 2.1 or net10.0).

**Language**
- Record spreads: `type Customer = { ...CustomerDetails; Id: CustomerId }` and `{ ...row; Id = … }`.
- Extension members can satisfy SRTP constraints (F# 11.2, preview in the 11.0.100 SDK).
- `reraise ()` after an `await` inside a computation expression (F# 11.2).
- Record constructors: `Person(Name = "Ada", Age = 36)` (F# 11.2).
- `#elif`, `#version`, `#:` host directives.
- Direct delegate construction preserving handler metadata; `NotNullIfNotNull` consumption.
- Parallel compilation on by default.

**Breaking:** `.fsi` files must repeat enforced contract attributes (FS3888); custom builders' final `do!` now uses `Bind`; enum bitwise ops require integral backing; language modes start at F# 8.

## F# 10 / .NET 10 (2025)

- `#warnon` for scoped warning suppression (and stricter `#nowarn` parsing).
- Access modifiers on individual auto-property accessors: `member val Balance = 0m with public get, private set`.
- `[<Struct>] ?x` optional parameters backed by `ValueOption`.
- `and!` in `task { }` expressions (an FSharp.Core addition).
- Type annotations on `let!`/`use!`/`and!` without parentheses; `use! _ = …`.
- Tail-call support in computation expressions via `ReturnFromFinal`/`YieldFromFinal`.
- Warning FS3873 for bare `{ 1..10 }` sequence expressions — write `seq { 1..10 }`.
- Attribute target enforcement (catches `[<Fact>] let test = …` with no `()`).
- Better trimming by default; parallel compilation in preview.

## F# 9 / .NET 9 (2024)

- **Nullable reference types**: `string | null`, `nullArgCheck`, `Unchecked.nonNull`, `<Nullable>enable</Nullable>`.
- DU `.Is*` properties: `contact.IsEmail`.
- Partial active patterns may return `bool` instead of `unit option`.
- Random functions on `List`/`Array`/`Seq`: `randomShuffle`, `randomChoice`, `randomChoices`, `randomSample` — each with `…With` (take a `Random`) and `…By` (take a randomizer) variants; `Array` also has `InPlace` forms.
- Empty computation expressions (`seq { }`) call `Zero`.
- Hash directives accept non-string arguments; `#nowarn FS0057`; `#help List.map` in FSI.
- `[<TailCall>]` misuse warning; enforced attribute targets.
- Struct DU field sharing; faster/allocation-free structural equality; integral range optimizations.
- `--realsig+` for true private visibility.
- C# collection-expression support for F# lists and sets.

## F# 8 / .NET 8 (2023)

- `_.Property` shorthand lambdas.
- Nested record field copy-and-update: `{ x with A.B = 1 }`.
- `while!` in computation expressions.
- `[<TailCall>]` attribute.
- Static members in interfaces; static abstract members (SRTP alternative).
- String interpolation improvements; `[<Struct>]` DU unnamed-field support.
- `try…with` in `seq { }`.

## F# 7 / .NET 7 (2022)

- **Static abstract members in interfaces** (generic math without SRTP).
- Required/init-only property support, `[<RequireQualifiedAccess>]` on more constructs.
- `_` discard in `use` bindings.

## F# 6 / .NET 6 (2021)

- `task { }` computation expression (resumable state machines).
- `[<InlineIfLambda>]`.
- Indexing with `expr[idx]` (brackets, no dot).
- `Async.Parallel` with `maxDegreeOfParallelism`.
- Implicit conversions and `op_Implicit` widening.
- Active patterns can be `[<return: Struct>]` for allocation-free partials.
- `List`/`Array`/`Seq` additions: `insertAt`, `insertManyAt`, `removeAt`, `removeManyAt`, `updateAt`.

## F# 5 / .NET 5 (2020)

- String interpolation `$"…"`.
- `nameof`.
- Open type declarations (`open type System.Math`).
- Applicative computation expressions (`and!`).
- `#r "nuget: …"` in scripts.
- `Map.change`, `Map.keys`, `Map.values`, `List.allPairs`, `Seq.insertAt` family groundwork.

## Pre-5 highlights still worth knowing

- F# 4.7: implicit `yield`, indentation relaxations.
- F# 4.6: anonymous records `{| X = 1 |}`.
- F# 4.5: `Span<'T>`/`byref`-like types, `ValueOption`, `match!`.
- F# 4.1: `Result<'T,'TError>`, struct records/DUs, `[<Struct>]` tuples, fixed bindings. *The F# 4.1 spec is still the base language specification.*

## Verified gaps on FSharp.Core 8.0.0.0

Measured by reflecting over the shipped assembly (.NET SDK 8.0.428), not inferred:

- **No `ValueOptionModule`** — the `voption` type exists, but `ValueOption.map`/`bind`/`defaultValue`/`toOption`/… do **not**.
- `OptionModule` has no `ofValueOption` / `toValueOption`.
- `ResultModule` on 8 already has the full set: `Bind, Contains, Count, DefaultValue, DefaultWith, Exists, Fold, FoldBack, ForAll, IsError, IsOk, Iterate, Map, MapError, ToArray, ToList, ToOption, ToValueOption`.

Lesson: the online FSharp.Core docs show the **latest** surface. When a lookup matters, reflect over the actual assembly:

```fsharp
let asm = typeof<int option>.Assembly
printfn "%A" (asm.GetName().Version)
asm.GetTypes()
|> Array.filter (fun t -> t.FullName <> null && t.FullName.Contains "OptionModule")
|> Array.iter (fun t ->
    t.GetMethods() |> Array.map (fun m -> m.Name) |> Array.distinct |> Array.sort
    |> String.concat ", " |> printfn "%s: %s" t.FullName)
```

## How to check at runtime

```fsharp
printfn "%A" (typeof<int list>.Assembly.GetName().Version)   // FSharp.Core version
#if NET10_0_OR_GREATER
// target-framework conditional
#endif
```

In scripts, `#version` `[F# 11]` prints the interactive toolchain version.
