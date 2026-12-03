# fsharp-stdlib examples

Runnable `.fsx` scripts. **All four were executed against .NET SDK 10.0.404 / FSharp.Core 10.1.0.0 (runtime .NET 10.0.15)** — this repo's `global.json` pin — and their output verified. They are not illustrative sketches.

```bash
dotnet fsi 01-option-result.fsx
dotnet fsi 02-strings-formatting.fsx
dotnet fsi 03-numerics-units.fsx
dotnet fsi 04-async-task.fsx
```

The `[Core 10]` additions are now **exercised live** rather than described: `Async.map`/`bind`/`catch`/`catchWith`/`result`, `Task.map`/`catch`, `Async.Await`, `Async.RunSynchronouslyImmediate`, the `ValueOption` module and the four option↔voption conversions. Genuinely `[Core 11]` APIs (`Async`/`Task.parallelLimit`, `Async.StartTaskImmediate`, `Task.startAsyncImmediate`, the `ValueTask` module, `print`/`printn`) remain **comments beside a working equivalent**, since they are absent on 10.1 — each confirmed by a failed compile.

| File | Covers | Notable verified findings |
|:--|:--|:--|
| `01-option-result.fsx` | `Option` and `Result` end to end: argument-order traps (`defaultValue`, `orElse`, `defaultWith`), `bind`/`filter`/`choose` pipelines, the `null`/`Nullable` boundary, DU-typed errors, `mapError` widening, a minimal `result { }` builder, bind-vs-applicative error accumulation, the `ValueOption` module, `Choice` conversion | The `ValueOption` module exists on **both** Core 8 and 10.1; only the four option↔voption **conversions** are `[Core 10]`. An earlier note here claimed the whole module was missing on 8 — that was wrong (see below) |
| `02-strings-formatting.fsx` | all 12 `String` module functions, a pipeable shim for the `System.String` members, every `printf` specifier, `%A` vs `%O`, interpolation (alignment, format holes, typed holes, `$$`), `StringBuilder` + `Printf.bprintf`, culture-correct parsing/formatting, `TryParse` active patterns | `String.length null = 0`; `int "oops"` throws `FormatException`; `%e` prints a 3-digit exponent |
| `03-numerics-units.fsx` | truncation vs rounding, integer division/remainder signs, `pown` vs `**`, float traps, structural equality, scoped `Checked` operators, generic math with `inline` + `LanguagePrimitives`, units of measure (incl. derived units and non-physical tags), operator prelude | `compare nan nan = 0` while `nan = nan` is `false`; `Set.ofList [nan; nan]` has **one** element; `byte 300 = 44` |
| `04-async-task.fsx` | cold `async` vs hot `task`, re-running a workflow, unbounded vs bounded fan-out (incl. a `SemaphoreSlim` `parallelLimit` for pre-Core-11), ambient vs explicit cancellation, `Async.OnCancel`, `Async.Catch`→`Choice` vs `Async.catch`→`Result`, `AwaitTask` wrapping vs `Async.Await` not wrapping, the seven `[Core 10]` `Async`/`Task` helpers, observable alternatives to `Async.Start`, `MailboxProcessor` | **`Async.Start` does not "silently swallow" failures** — on .NET Core the exception is unhandled on a thread-pool thread and **terminates the process** (confirmed on .NET 8 and 10). `Async.AwaitTask` really does deliver `AggregateException` so `with :? FileNotFoundException` does not fire, while **`Async.Await` `[Core 10]` delivers the original exception** and the same handler does fire |

## Reading order

1. `01` — the two types you reach for in every F# program.
2. `02` — the module that surprises people by being only twelve functions.
3. `03` — where silent wrongness lives (truncation, NaN, float money, non-`inline` generics).
4. `04` — the cold/hot distinction, then cancellation, then error observability.

Each script is self-contained and prints a labelled trace, so diffing its output after an FSharp.Core upgrade is a cheap way to spot behaviour changes — which is exactly how the Core 8 → 10.1 deltas above were found.

## A methodology note

The first pass of these notes asserted "FSharp.Core 8 has no `ValueOption` module", derived from reflecting for a type named `ValueOptionModule`. The module actually compiles to `Microsoft.FSharp.Core.ValueOption`, so the probe was wrong even though the symptom (a failing `ValueOption.ofOption`) was real. **Probe availability by compiling the call**, and use reflection only to enumerate:

```fsharp
let _ = Async.result 1 |> Async.map ((+) 1)   // compiles on 10.1, fails on 8
```
