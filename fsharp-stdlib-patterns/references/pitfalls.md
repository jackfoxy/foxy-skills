# Pitfalls catalogue

Surprises that are *correct behaviour*, with the cause and the fix. Items marked **(verified)** were reproduced on **.NET 10.0.15 / FSharp.Core 10.1.0.0** (SDK 10.0.404) — see the `examples/` folders of the companion skills.

## Laziness

**A `seq` enumerated twice runs twice.** **(verified)**
```fsharp
let mutable calls = 0
let s = seq { for i in 1..5 -> (calls <- calls + 1; i) }
let n = Seq.length s        // 5 calls
let t = Seq.sum s           // 5 more → calls = 10
```
*Fix:* materialize once (`List.ofSeq`) or `Seq.cache`.

**`Seq.take n` does not throw when called — only when enumerated.** **(verified)** The exception appears far from the `take`.
*Fix:* `Seq.truncate` tolerates short input.

**`Seq.sortBy`/`groupBy`/`rev`/`countBy` buffer the entire sequence** despite returning a `seq`. **(verified)** On an infinite sequence they hang.

**A `seq` over a mutable collection sees later mutations.** **(verified)** `acc.Add` after building the view changes the view's contents; mutating *during* enumeration throws `InvalidOperationException`.
*Fix:* snapshot with `List.ofSeq`/`Array.ofSeq`.

**Side effects in `Seq.map` happen per enumeration, not once.**
*Fix:* `Seq.iter` for effects, or materialize.

**A `seq` over a `StreamReader` may not dispose on partial enumeration.**
*Fix:* `use` inside `seq { }`, or read eagerly.

## Numerics

**`List.sum`/`Array.sum`/`Seq.sum` are CHECKED; `+` is not.** **(verified)**
```fsharp
Int32.MaxValue + 1                      // -2147483648, silent wrap
[ Int32.MaxValue; 1 ] |> List.sum       // OverflowException
```
*Fix:* `List.sumBy int64`.

**Conversions truncate toward zero and do not round.** `int -3.7 = -3`, not `-4`.
*Fix:* `floor`, `ceil`, or `Math.Round` with an explicit `MidpointRounding`.

**`round` is banker's rounding.** `round 2.5 = 2.0`, `round 3.5 = 4.0`.
*Fix:* `Math.Round(x, MidpointRounding.AwayFromZero)`.

**`byte 300 = 44`** — conversions are unchecked and wrap. **(verified)**
*Fix:* `open Microsoft.FSharp.Core.Operators.Checked` in a narrow scope.

**Integer `%` keeps the dividend's sign.** `-7 % 3 = -1`. **(verified)**
*Fix:* `((a % n) + n) % n`.

**`**` is float-only.** `2 ** 3` fails to compile.
*Fix:* `pown 2 3`.

**`float` is wrong for money.** `0.1 * 3.0 = 0.30000000000000004`. **(verified)**
*Fix:* `decimal`, or integer minor units.

**NaN violates ordering.** `nan = nan` is `false`, but `compare nan nan = 0`, and `Set.ofList [nan; nan]` has **one** element. **(verified)**
*Fix:* filter NaN before sorting, deduping, or using floats as keys.

**A non-`inline` numeric helper gets locked to `int`.**
*Fix:* `inline` + `LanguagePrimitives.GenericZero`.

## Collections

**`Map.ofList` silently keeps the LAST duplicate key.** **(verified)** Indexing records by a non-unique id loses data with no warning.
*Fix:* check with `countBy` first, or use `groupBy` for a lossless index.

**`Set.map` can shrink the set.** **(verified)** `set [1; -1] |> Set.map abs` has one element — correct set semantics.

**`Set.ofList` sorts; `List.distinct` preserves first-seen order.** **(verified)** Using a `Set` to dedupe silently reorders.

**`List.length` is O(n)** — catastrophic as a loop guard. **(verified: 200 000-element list, 100 calls = 187 ms vs 1.8 ms for an array.)**
*Fix:* `isEmpty`, pattern matching, or an array.

**`List.item` is O(n)** — indexing in a loop is O(n²). **(verified: 307 ms vs 0.0 ms over 20 000 elements.)**

**`xs @ [x]` in a loop is O(n²).** **(verified: 3119 ms and 6.25 GB allocated for 20 000 appends, vs 3.4 ms / 1.2 MB for prepend-then-reverse.)**
*Fix:* prepend and `List.rev`, or `ResizeArray`.

**`take`/`skip` throw on short input; `truncate` does not.** **(verified)** There is no safe `skip`.

**`zip` throws on length mismatch.** **(verified)** `ArgumentException`.
*Fix:* truncate to the shorter length first.

**`Seq` has no `partition`, `partitionWith`, `unzip`, or `splitAt`.** **(verified)** They cannot be done lazily in one pass — note `List`/`Array`/`Set` *did* gain `partitionWith` in Core 10 while `Seq` did not.
*Fix:* materialize, or `filter` twice.

**`Map` has no `union`/`merge`/`choose`/`mapKeys`; `Set` has no `choose`/`tryFind`/`sum`.** **(verified)**
*Fix:* one-line `fold`, or route through `Seq`.

**`Map`/`Set` keys require `comparison`, not just `equality`.** **(verified)** `Map<StringBuilder,_>` is a compile error while `Dictionary<StringBuilder,_>` is fine.

**`dict` throws `NotSupportedException` on `Add`** despite being typed `IDictionary`. **(verified)**
*Fix:* `readOnlyDict` when the type should tell the truth.

**`Array.sortInPlaceBy` is not stable; `Array.sortBy`/`List.sortBy` are.**
*Fix:* use the copying form when ties must preserve order.

**`Array.copy` is shallow.** An array of mutable objects shares its elements.

**Arrays have structural equality in F#** (`[|1;2|] = [|1;2|]` is `true`), unlike C#. **(verified)** Convenient in tests, surprising for cache keys.

**`Seq.isEmpty` pulls one element.** **(verified)** On an effectful sequence that is an observable side effect.

## Options and Results

**Argument order differs between look-alikes.** `Option.defaultValue d opt` (pipes) vs `defaultArg opt d` (does not). `Option.orElse fallback primary` — the *fallback* is first.

**`Option.orElse` evaluates its fallback eagerly.**
*Fix:* `Option.orElseWith`.

**`Option.forall p None = true` but `Option.exists p None = false`.** **(verified)**

**`Result.toOption` discards the error.**

**`Result.defaultWith` takes `'Error -> 'T`; `Option.defaultWith` takes `unit -> 'T`.** Not interchangeable.

**The four option↔voption conversions are `[Core 10]`.** **(verified on both SDKs)** `ValueOption.ofOption`, `ValueOption.toOption`, `Option.ofValueOption`, `Option.toValueOption` do not exist on FSharp.Core 8 — the rest of the `ValueOption` module does. (An earlier revision of these notes claimed the whole module was missing on 8; that was wrong, and came from probing for a type named `ValueOptionModule` when the module actually compiles to `Microsoft.FSharp.Core.ValueOption`. Probe availability by compiling, not by guessing type names.)

**`Some (Some x)` usually means a `map` that should have been a `bind`.**

**`Result` keeps only the first error across independent validations.**
*Fix:* an applicative — see [error-handling.md](error-handling.md#accumulating-errors).

## Async and Task

**`Async.Start` leaves failures unobservable — and on .NET Core the unhandled exception TERMINATES THE PROCESS.** **(verified)** The widespread "exceptions are silently swallowed" claim describes .NET Framework.
*Fix:* `Async.StartWithContinuations`, or `Async.StartAsTask` + `Async.Catch` and observe the task.

**`Async.AwaitTask` wraps failures in `AggregateException`.** **(verified)** `with :? FileNotFoundException` will not fire.
*Fix:* `[Core 10]` `Async.Await`, or match `.InnerException`.

**A built `async` that is never started does nothing.** `let _ = async { ... }` is a silent no-op; the same code as `task { }` has already run.

**`Async.Catch` returns `Choice`; `Async.catch` `[Core 10]` returns `Result`.** The capitalization is the only hint.

**`task { }` has no ambient cancellation token.** Only `async` does (`Async.CancellationToken`).
*Fix:* accept a `CancellationToken` parameter and pass it to every call.

**`Async.Parallel` over thousands of IO workflows exhausts connections.**
*Fix:* `maxDegreeOfParallelism`, or `[Core 11]` `Async.parallelLimit` (absent on Core 10 — verified).

**`Task.parallelLimit` needs factories, not started tasks.** `Seq.map fetch` has already started everything.

**`ValueTask` is single-consumption.** Awaiting twice or piping through two transformations is undefined.

**`Async.RunSynchronously` on a UI or request thread deadlocks or starves the pool.**

**Cancellation is only checked at binds.** A long synchronous stretch inside `async` never cancels.

## Language-level traps that bite stdlib use

**A lowercase identifier in a pattern BINDS instead of comparing.**
```fsharp
let maxRetries = 3
match n with
| maxRetries -> "at limit"       // always matches; shadows maxRetries
| _ -> "below"                   // unreachable (warning FS0026)
```
*Fix:* `[<Literal>]` and a capitalized name, or a `when` guard.

**Two records sharing a field name: a bare `x.Field` lambda resolves to the LAST-DECLARED type.** **(verified)**
```fsharp
type Order = { Id: int; CustomerId: int }
type Customer = { CustomerId: int; Name: string }

orders |> List.map (fun o -> o.CustomerId)       // FS0001: expects Customer, given Order
orders |> List.map (fun (o: Order) -> o.CustomerId)   // fine
```
The error points at the *collection*, not the lambda, which makes it confusing. *Fix:* annotate the lambda parameter, or avoid duplicate field labels across records in the same namespace (`[<RequireQualifiedAccess>]` does not help here).

**Value restriction on a generic non-function value.** **(verified)**
```fsharp
let failing = async { return failwith "boom" }    // FS0030
```
*Fix:* annotate (`: Async<int>`) or make it a function.

**`let mutable` cannot be captured by a closure, `async`, or `task`.**
*Fix:* a `ref` cell.

**`!` and `:=` for ref cells are removed.** Use `.Value` and `.Value <-`.

**`%A` is reflection-based and hundreds of times slower than typed specifiers.** **(verified)** 20 000 calls on .NET 10: `sprintf "%A" (1, "a", [1; 2])` took **2927 ms / 486 MB allocated**, `sprintf "%d %s"` **13.4 ms / 4.5 MB**, interpolation **6.5 ms / 1.1 MB** — ~220× and ~450× respectively. (On .NET 8 the same test gave 3368 / 6.0 / 14.2 ms; interpolation got much faster and is now the cheapest option.) This is the most common silent performance regression in F# logging.
*Fix:* `%s`/`%d`, interpolation (now the fastest), or `[Core 11]` `print`/`printn`.

**A `string` variable cannot be a format string.** `printfn s` fails to compile.

**`String.length null = 0` but `(null: string).Length` throws.** **(verified)** Module functions tolerate null; instance members do not.

**`int "abc"` throws `FormatException`** — conversions parse and throw. **(verified)**
*Fix:* `Int32.TryParse`.

**`Double.Parse` with the current culture reads `"1,5"` differently per locale.**
*Fix:* always pass `CultureInfo.InvariantCulture` for machine-readable input. **(verified: `"1,5"` with invariant `NumberStyles.Float` is unparseable.)**

**`[F# 10]` bare `{ 1..10 }` warns (FS3873).** Write `seq { 1..10 }`.

**Attributed `type`/`module` declarations cannot directly follow a do-expression in a `.fsx` script** (FS0010). **(verified)**
*Fix:* move them above the first statement.

**Records containing functions have no equality and cannot be `Map` keys or `distinct`ed.**
*Fix:* `[<CustomEquality>]`, or keep functions out of data.

**`Unchecked.defaultof<'T>` reintroduces `null` typed as a record** — it fails far from the cause.

**`lock` on a value type boxes a new object each call and locks nothing.**

**`Event.add` has no unsubscribe**, so long-lived publishers leak subscribers.
*Fix:* `Observable.subscribe` and dispose.

## Diagnosing a surprise

1. Is a `seq` involved? → suspect laziness or double enumeration.
2. Is the result numerically off? → truncation, banker's rounding, float money, or checked `sum`.
3. Did data disappear? → `Map.ofList` duplicate keys, `Set` dedupe, `Set.map` shrinking, `distinct` with custom equality.
4. Did an exception come from nowhere? → `take`/`skip`/`head`/`find`/`item`/`zip`, or a deferred `Seq.take`.
5. Did a `match` branch never fire? → lowercase pattern binding (check for FS0026).
6. Did an async failure vanish or kill the process? → `Async.Start`, or an unobserved task.
7. Is it slow? → [performance-tricks.md](performance-tricks.md).
