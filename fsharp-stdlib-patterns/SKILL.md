---
name: fsharp-stdlib-patterns
description: Applied F# standard-library techniques — task recipes (grouping, batching, parsing, memoization, retry, tree building, diffing), composition and partial-application idioms, error-handling pipelines with Option/Result and custom computation expressions, performance tricks, and a catalogue of FSharp.Core pitfalls with their fixes. Use when you know which function you need but not the idiomatic way to combine them, when a pipeline is awkward or slow, or when F# gives a surprising result.
user-invocable: true
disable-model-invocation: false
---

# fsharp-stdlib-patterns

Reference skills tell you *what exists*: [fsharp-stdlib](../fsharp-stdlib/SKILL.md) for FSharp.Core, [fsharp-collections](../fsharp-collections/SKILL.md) for the collection modules, [fsharp-coding](../fsharp-coding/SKILL.md) for the language. **This skill is about combining them well.**

## Use it for

- "How do I do X idiomatically?" → [references/recipes.md](references/recipes.md)
- "This pipeline is ugly / I'm fighting the pipe operator" → [references/idioms.md](references/idioms.md)
- "How do I thread errors through this without a mess?" → [references/error-handling.md](references/error-handling.md)
- "Why is this slow?" → [references/performance-tricks.md](references/performance-tricks.md) and [fsharp-collections/references/performance.md](../fsharp-collections/references/performance.md)
- "F# gave me a surprising answer" → [references/pitfalls.md](references/pitfalls.md)

All measurements and `[Core N]` markers were verified on this repo's pin: **.NET 10.0.15 / FSharp.Core 10.1.0.0** (SDK 10.0.404 via `global.json`).

## The five habits that most improve F# code

**1. Convert at the boundary, stay typed inside.** Every `null`, exception, untyped string, and `obj` becomes an `option`/`Result`/DU in the first function that touches it. Nothing past the boundary should have to defend itself.

**2. One pass, one function.** `filter |> map` is `choose`. `map |> concat` is `collect`. `tryFind |> Option.map` is `tryPick`. `length = 0` is `isEmpty`. `tryFind + add` is `Map.change`. Reaching for the fused function is almost always both clearer and faster.

**3. Prefer total functions.** `tryHead` over `head`, `truncate` over `take`, `tryFind` over `find`, `Map.tryFind` over `Map.find`. An exception from a collection function is nearly always a design smell rather than a genuine fault.

**4. Make illegal pipelines unrepresentable.** If a pipeline needs a comment explaining the order, extract a named function. If a tuple has more than three elements, make it a record. If a `bool` parameter picks behaviour, take a DU.

**5. Measure before optimizing, then optimize the allocation.** In F# the allocation rate usually drives cost; the fix is fusing stages, choosing `voption`/`[<Struct>]`, or dropping to a loop — not micro-tuning the lambda.

## Quick recipe index

| Task | Approach | Detail |
|:--|:--|:--|
| Frequency count | `countBy` → `Map.ofSeq`, or `Map.change` fold | [recipes](references/recipes.md#counting-and-grouping) |
| Group into buckets | `groupBy`, or `Map.change` with a list accumulator | [recipes](references/recipes.md#counting-and-grouping) |
| Index records by key | `List.map (fun r -> r.Id, r) |> Map.ofList` — **check duplicates first** | [recipes](references/recipes.md#indexing-and-joining) |
| Join two collections | index one into a `Map`, then `choose` over the other | [recipes](references/recipes.md#indexing-and-joining) |
| Batch for an API | `chunkBySize` + bounded async | [recipes](references/recipes.md#batching-and-streaming) |
| Stream a big file | `File.ReadLines` + `Seq` pipeline | [recipes](references/recipes.md#batching-and-streaming) |
| Parse text to a domain type | `TryParse` active patterns + `Result` | [recipes](references/recipes.md#parsing) |
| Memoize | `Dictionary` closure, or `Lazy` for a single value | [recipes](references/recipes.md#memoization) |
| Retry with backoff | recursive `async` with `Result` | [recipes](references/recipes.md#retry-and-resilience) |
| Build a tree from flat rows | group by parent, then recurse | [recipes](references/recipes.md#trees-and-recursion) |
| Diff two collections | `Set` algebra on keys, then compare values | [recipes](references/recipes.md#diffing) |
| Running total / moving average | `scan`, `windowed` | [recipes](references/recipes.md#windows-and-running-values) |
| Validate many fields, report all errors | applicative `Result`, not `bind` | [error-handling](references/error-handling.md#accumulating-errors) |
| Chain fallible steps | `Result.bind`, or a `result { }` builder | [error-handling](references/error-handling.md#the-result-builder) |
| Dedupe preserving order | `List.distinctBy` (not `Set`) | [pitfalls](references/pitfalls.md) |
| Natural / multi-key sort | `sortBy` on a tuple; `sortWith` for mixed directions | [recipes](references/recipes.md#sorting) |

## Workflow

**Writing:** sketch the pipeline with the most obvious functions, then apply habit 2 — collapse adjacent stages into their fused equivalents. Name any lambda longer than one line. Check the result against [pitfalls.md](references/pitfalls.md) if anything about the output surprises you.

**Reviewing:** scan for `head`/`find`/`item`/`take` (unguarded exceptions), `@` or `List.length` inside loops, `Map.ofList` on possibly-duplicated keys, a `seq` bound to a name and used twice, `%A` in a log statement, `Option.get`/`.Value`, `failwith` where a `Result` belongs, and `obj`/`null` past a boundary.

**Debugging a surprise:** check [pitfalls.md](references/pitfalls.md) first — most "F# is broken" moments are one of about twenty known behaviours (laziness, checked `sum`, NaN ordering, duplicate-key loss, `Set.map` shrinking, banker's rounding, shadowing in patterns).

## Reference map

| Topic | File |
|:--|:--|
| Composition, partial application, pipe discipline, custom operators, shim modules, point-free limits | [references/idioms.md](references/idioms.md) |
| Concrete task recipes with runnable code | [references/recipes.md](references/recipes.md) |
| `Option`/`Result` pipelines, `result`/`option`/`validation` builders, applicative accumulation, exception boundaries | [references/error-handling.md](references/error-handling.md) |
| Allocation, fusion, inlining, struct choices, caching, parallelism, measuring | [references/performance-tricks.md](references/performance-tricks.md) |
| Catalogue of surprises with causes and fixes | [references/pitfalls.md](references/pitfalls.md) |

Runnable, verified examples: [examples/](examples/) — see [examples/README.md](examples/README.md).
