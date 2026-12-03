# fsharp-stdlib examples

Runnable `.fsx` scripts. **All four were executed against .NET SDK 8.0.428 / FSharp.Core 8.0.0.0** and their output verified — they are not illustrative sketches.

```bash
dotnet fsi 01-option-result.fsx
dotnet fsi 02-strings-formatting.fsx
dotnet fsi 03-numerics-units.fsx
dotnet fsi 04-async-task.fsx
```

Because they target FSharp.Core 8, APIs added later (`Async.Await`, `Task.parallelLimit`, `Async.catch`, `Task.map`, the `ValueOption` module, `print`/`printn`) appear as **comments next to the hand-rolled equivalent**, so the scripts stay runnable on an older pin and still show the modern form.

| File | Covers | Notable verified findings |
|:--|:--|:--|
| `01-option-result.fsx` | `Option` and `Result` end to end: argument-order traps (`defaultValue`, `orElse`, `defaultWith`), `bind`/`filter`/`choose` pipelines, the `null`/`Nullable` boundary, DU-typed errors, `mapError` widening, a minimal `result { }` builder, bind-vs-applicative error accumulation, `Choice` conversion | FSharp.Core 8 has **no `ValueOption` module** and no `Option.ofValueOption`/`toValueOption` — the script hand-rolls them |
| `02-strings-formatting.fsx` | all 12 `String` module functions, a pipeable shim for the `System.String` members, every `printf` specifier, `%A` vs `%O`, interpolation (alignment, format holes, typed holes, `$$`), `StringBuilder` + `Printf.bprintf`, culture-correct parsing/formatting, `TryParse` active patterns | `String.length null = 0`; `int "oops"` throws `FormatException`; `%e` prints a 3-digit exponent |
| `03-numerics-units.fsx` | truncation vs rounding, integer division/remainder signs, `pown` vs `**`, float traps, structural equality, scoped `Checked` operators, generic math with `inline` + `LanguagePrimitives`, units of measure (incl. derived units and non-physical tags), operator prelude | `compare nan nan = 0` while `nan = nan` is `false`; `Set.ofList [nan; nan]` has **one** element; `byte 300 = 44` |
| `04-async-task.fsx` | cold `async` vs hot `task`, re-running a workflow, unbounded vs bounded fan-out (incl. a pre-Core-11 `SemaphoreSlim` `parallelLimit`), ambient vs explicit cancellation, `Async.OnCancel`, `Async.Catch`→`Choice`, `AwaitTask` exception wrapping, observable alternatives to `Async.Start`, `MailboxProcessor` with reply channels and `Error` | **`Async.Start` does not "silently swallow" failures** — on .NET Core the exception is unhandled on a thread-pool thread and **terminates the process**. `Async.AwaitTask` really does deliver `AggregateException`, so `with :? FileNotFoundException` does not fire |

## Reading order

1. `01` — the two types you reach for in every F# program.
2. `02` — the module that surprises people by being only twelve functions.
3. `03` — where silent wrongness lives (truncation, NaN, float money, non-`inline` generics).
4. `04` — the cold/hot distinction, then cancellation, then error observability.

Each script is self-contained and prints a labelled trace, so diffing its output after an FSharp.Core upgrade is a cheap way to spot behaviour changes.
