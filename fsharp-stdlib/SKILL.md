---
name: fsharp-stdlib
description: Reference for FSharp.Core — the F# standard library — covering Option/ValueOption/Result, String and printf formatting, numerics and operators, LanguagePrimitives and generic math, Async/Task/ValueTask modules (including the FSharp.Core 10/11 transformation helpers), Lazy, ref cells, events/observables, exceptions, and conversion/interop functions. Use when looking up an FSharp.Core function, choosing between stdlib options, or writing code against the F# standard library.
user-invocable: true
disable-model-invocation: false
---

# fsharp-stdlib — FSharp.Core reference

FSharp.Core is the only library every F# program references. This skill covers its **non-collection** surface; collections (List/Array/Seq/Map/Set) are in [fsharp-collections](../fsharp-collections/SKILL.md), and applied tricks are in [fsharp-stdlib-patterns](../fsharp-stdlib-patterns/SKILL.md).

**Authority order:** the [FSharp.Core API docs](https://fsharp.github.io/fsharp-core-docs/) win over this skill; this skill wins over recollection. Version-gated APIs are marked `[Core N]`, checked against this repo's pin — **.NET 10.0.404 SDK / FSharp.Core 10.1.0.0** (`global.json`) — with FSharp.Core 8 as the comparison point. See [references/versions.md](references/versions.md) for the verified boundary.

## The shape of FSharp.Core

| Namespace | What lives there | Auto-opened |
|:--|:--|:--|
| `Microsoft.FSharp.Core` | `Operators` (the global prelude), `Option`, `ValueOption`, `Result`, `String`, `Printf`, `LanguagePrimitives`, `ExtraTopLevelOperators`, attributes | yes |
| `Microsoft.FSharp.Collections` | `List`, `Array`, `Seq`, `Map`, `Set`, `Array2D`/`3D`/`4D` | yes |
| `Microsoft.FSharp.Control` | `Async`, `Task`, `ValueTask`, `Event`, `Observable`, `Lazy`, `MailboxProcessor` | yes |
| `Microsoft.FSharp.Text` | `printf`-family format machinery | yes |
| `Microsoft.FSharp.Reflection` | `FSharpType`, `FSharpValue` (DU/record/tuple reflection) | no — `open` it |
| `Microsoft.FSharp.Quotations` | code quotations (`<@ … @>`), `Expr`, `Patterns` | no — `open` it |
| `Microsoft.FSharp.Linq` | `Nullable` operators, query expressions | no — `open` it |
| `Microsoft.FSharp.NativeInterop` | `NativePtr` | no, and `--nowarn:9` |

Everything in the auto-opened set is available with **no `open`** — that is why `printfn`, `id`, `ignore`, `fst`, `failwith`, `List.map` just work.

## Decision tables

**Absence and failure**

| Need | Use | Notes |
|:--|:--|:--|
| A value may be missing, no reason needed | `'T option` | heap-allocated; pattern-matchable |
| Same, in a hot loop / struct context | `'T voption` (`ValueOption`) | struct; `ValueSome`/`ValueNone`; option↔voption conversions are `[Core 10]` |
| Failure with a reason the caller handles | `Result<'T,'Error>` | make `'Error` a DU, not `string` |
| Failure that is a bug or unrecoverable | exception (`failwith`, `invalidArg`) | don't model control flow with it |
| Interop with `null`-returning .NET API | `Option.ofObj` / `Option.ofNullable` | convert at the boundary |
| Many independent failures to report | `Result<'T, 'Error list>` + applicative | see patterns skill |

**Async**

| Need | Use |
|:--|:--|
| F#-native, composable, cancellation-implicit | `Async<'T>` / `async { }` |
| .NET interop, eager, hot-path | `Task<'T>` / `task { }` |
| Avoid allocation on synchronous completion | `ValueTask<'T>` (single-consumption!) |
| Bounded fan-out | `Async.Parallel(xs, maxDegreeOfParallelism = n)` today; `Task.parallelLimit` / `Async.parallelLimit` are `[Core 11]` |
| Short transformation without a CE | `Task.map` / `Async.map` / `.bind` / `.catch` `[Core 10]` |

**Formatting text**

| Need | Use |
|:--|:--|
| Type-checked formatting, `%A` debug dumps | `printf`/`sprintf`/`failwithf` |
| Readable value splicing | interpolated strings `$"{x}"` |
| Writing an already-`string`-able value | `print` / `printn` `[Core 11]` — no format layer (absent on 10.1) |
| Building large strings in a loop | `System.Text.StringBuilder` |

## Core rules that bite

- **`Operators` is the prelude.** `id`, `ignore`, `fst`, `snd`, `not`, `compare`, `max`, `min`, `abs`, `fst`, `box`/`unbox`, `string`, `int`, `float`, `nameof`, `typeof`, `defaultArg`, `failwith`, `raise`, `reraise`, `lock`, `using`, `seq`, `dict`, `set`, `async`/`task` builders all come from there. Don't re-implement them.
- **`string x` is not `x.ToString()`.** `string` is an inlined conversion with fast paths and culture-invariant behavior for primitives; it also handles `null` (returns `""` for a null string).
- **`compare`/`=` are structural.** Records, DUs, tuples, lists, arrays, sets, maps compare by contents. Functions have *no* equality — `[<CustomEquality>]` or a wrapper is needed when a type contains one.
- **`float` NaN breaks ordering.** `compare nan nan = 0` but `nan = nan` is `false`. Sorting/`distinct` on floats with NaN is a trap.
- **`ignore` needs its type.** `ignore` is generic; in pipelines prefer `|> ignore` over `ignore x` to keep inference stable, and use `Task.ignore<'T>` `[Core 10]` where an explicit type argument is required.
- **`ref` cells are not mutable locals.** Prefer `let mutable`; use `ref` only when the cell must be captured or passed. `!` as deref is removed in modern F# — use `.Value`.
- **`Lazy<'T>` is memoized and thread-safe by default**; `lazy expr` builds one. Forcing is `.Value` (or `Lazy.force`).
- **Exceptions from `async`/`task` differ.** `Async.AwaitTask` wraps in `AggregateException`; `Async.Await` `[Core 10]` propagates the single underlying exception.

## Workflow

**Looking up a function:** identify the module from the decision tables → open the matching `references/` file → confirm the exact signature and argument order (FSharp.Core is consistently *function-first, data-last*, so it pipes).

**Choosing between near-duplicates:** `find` vs `tryFind` (exception vs option), `fold` vs `foldBack` (direction), `map` vs `iter` (value vs effect), `Async.Catch` (returns `Choice`) vs `Async.catch` (returns `Result`) `[Core 10]`. Prefer the `try`-prefixed and `Result`-returning forms in library code.

**Writing against it:** stay point-free where the pipeline reads naturally, annotate at public boundaries, and translate every `null`/exception-throwing .NET result into `option`/`Result` at the boundary.

**Version gating:** if a target project pins an older `FSharp.Core`, APIs marked `[Core 10]`/`[Core 11]` may be absent. Check `global.json` and the `.fsproj` `<PackageReference Update="FSharp.Core" …>` first, and when it matters **probe by compiling** rather than trusting a type name — see [references/versions.md](references/versions.md).

## Reference map

| Topic | File |
|:--|:--|
| `Option`, `ValueOption`, `Result`, `Choice`, conversions, interop with `null`/`Nullable` | [references/option-result.md](references/option-result.md) |
| `String` module, `printf` family and format specifiers, interpolation, `StringBuilder`, `print`/`printn`, culture | [references/strings-formatting.md](references/strings-formatting.md) |
| Numeric types, conversion operators, arithmetic/comparison/bitwise operators, `LanguagePrimitives`, generic math, units of measure | [references/numerics-operators.md](references/numerics-operators.md) |
| `Async` module, `task`/`Task`/`ValueTask` modules, cancellation, bounded concurrency, `MailboxProcessor` | [references/async-task.md](references/async-task.md) |
| `Operators` prelude, `Lazy`, `ref`, `Event`/`Observable`, exceptions, `Unchecked`, `Reflection`, `Quotations`, attributes | [references/core-utilities.md](references/core-utilities.md) |
| Version history of FSharp.Core additions (F# 6 → 11) | [references/versions.md](references/versions.md) |

Runnable examples: [examples/](examples/) — see [examples/README.md](examples/README.md).
