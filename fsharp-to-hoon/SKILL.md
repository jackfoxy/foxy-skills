---
name: fsharp-to-hoon
description: Convert F# code to Hoon with the same observable behavior — F# types to molds (records, discriminated unions, option/Result, list/Map/Set, generics, recursive types), modules to cores, functions to gates and arms, pattern matching to ?-/?+/?~, pipelines and partial application to cury/cork, exceptions and computation expressions to each/unit guards, classes and interfaces to doors and gate records. Flags the semantic gaps (int32 overflow, @ud underflow, float rounding, UTF-16 strings, unordered maps, @ud dot formatting) that break isomorphism. Use when porting F# to Urbit, translating an F# type or function to Hoon, or checking a port for behavioral drift.
user-invocable: true
disable-model-invocation: false
---

# fsharp-to-hoon

Translate F# to Hoon so that every function produces the same output for the
same input. Not a syntax transliteration: Hoon is structurally typed, untyped
at runtime, bignum-native and pure, so several F# behaviors must be recreated
on purpose.

Companions. F#: [fsharp-coding](../fsharp-coding/SKILL.md),
[fsharp-collections](../fsharp-collections/SKILL.md),
[fsharp-stdlib](../fsharp-stdlib/SKILL.md). Hoon:
[hoon-style-guide](../hoon-style-guide/SKILL.md) (**all emitted Hoon follows it**),
[hoon-type-system](../hoon-type-system/SKILL.md),
[hoon-data-structures](../hoon-data-structures/SKILL.md),
[hoon-parsing](../hoon-parsing/SKILL.md) (string parsing),
[hoon-test-workflow](../hoon-test-workflow/SKILL.md). Whole-app ports:
[urbit-port-paradigm](../urbit-port-paradigm/SKILL.md).

References:

- [references/types.md](references/types.md) — F# type → mold, every kind
- [references/functions.md](references/functions.md) — syntax, functions, modules, CEs, classes → gates/arms/cores/doors
- [references/stdlib-map.md](references/stdlib-map.md) — List/Array/Seq/Map/Set/Option/Result/String/numeric function tables
- [references/worked-example.md](references/worked-example.md) — a recursive evaluator, F# and Hoon side by side, with verified vectors

## Core mapping

| F# | Hoon |
|---|---|
| `namespace` / `module` | file in `/lib` (functions) + `/sur` (types); nested module → nested `\|%` arm |
| `type` alias / record / DU | `+$` mold in `/sur` |
| generic type `T<'a>` | mold builder `\|$  [a]` arm |
| `let f x = …` (top level) | `++  f` arm holding a `\|=` gate |
| `let rec … and …` | sibling arms in one core |
| local `let` | `=/` |
| lambda | `\|=(x=@ud …)`, or `cury`/`curr`/`cork` |
| generic function | wet gate `\|*`, or `\|*  a=mold` returning a dry `\|=` |
| `match` (complete) / with `_` | `?-` / `?+` |
| `option` / `Result` | `(unit a)` / `(each a e)` or a custom `$%` |
| exception thrown and never caught | `~\|  msg  !!` |
| exception caught | return `each`/`unit`; `mule` only at a boundary |
| class / object / interface | door `\|_` / record of `$-` gates |
| `mutable`, `ref`, loops | rebinding with `=.`, `\|-` traps, `roll` |
| `async` / `task` / I/O | not in pure Hoon: Gall cards, threads, scries at the boundary |

## Workflow

1. **Inventory.** List every type and top-level function with its signature.
   Get the signatures from the compiler (`dotnet fsi` + hover, or `.fsi`), not
   by reading — inferred generics and SRTP constraints matter.
2. **Fix numeric semantics per value** before writing any mold:
   non-negative and bounded → `@ud`; can go negative → `@sd`; relies on
   wraparound (hashes, checksums, PRNG, bit tricks) → `@ud` + explicit mask;
   `float` → `@rd`; `decimal` → scaled integer. See types.md §Numbers.
3. **Write `/sur`.** One `+$` per F# type, same order as the F# file
   (F# file order is already dependency order). Name: PascalCase → kebab-case.
4. **Write `/lib`.** One arm per top-level function, `^-` cast on every gate
   (the F# signature becomes the cast). Keep F# evaluation order where it is
   observable (crash vs. value, which error wins).
5. **Choose an error story per function**: F# `Result`/`option` → `each`/`unit`;
   `failwith`/`invalidArg` on a precondition → `~|` + `!!`; `try … with`
   in pure code → refactor the callee to return `each`.
6. **Prove isomorphism with shared vectors.** Run the F# with `dotnet fsi`,
   print input/output pairs including edge cases (0, negatives, int32 bounds,
   empty collections, non-ASCII text, NaN), and assert the same pairs in a
   `/tests/lib/*.hoon` file. Every case in the worked example came from
   `examples/calc.fsx`.

## Isomorphism breakers — check every port

| # | F# behavior | Hoon default | Fix |
|---|---|---|---|
| 1 | `int` wraps at 2³¹ (unchecked) | `@sd` is a bignum | if overflow is reachable, mask (types.md §Fixed-width) or prove it isn't |
| 2 | `uint` wraps; `int` goes negative | `(sub 2 3)` **crashes** | `@sd` for anything that can go negative; guard `@ud` subtraction |
| 3 | `/` and `%` truncate toward zero | `div`/`mod` on `@ud` only | `fra:si`/`rem:si` on `@sd` (both truncate; `rem` takes dividend's sign) |
| 4 | `nan <> nan`, `-0.0 = 0.0` | `=` is noun equality: NaN = NaN, -0 ≠ +0 | compare floats with `equ:rd` |
| 5 | `String.Length` counts UTF-16 units | `(lent tape)` counts **bytes** | `(lent (tuba tape))` counts code points; surrogate pairs still differ |
| 6 | `Map`/`Set` iterate in key order | `map`/`set` iterate in hash order | `mop` `((on k v) lth)` when order is observable; or `sort` the `tap` |
| 7 | `string 1000` = `"1000"` | `(scow %ud 1000)` = `"1.000"` | `(a-co:co n)`; parse with `(rush t dem)` |
| 8 | `compare` is total and generic | no generic `<` | `lth`/`gth` (`@ud`), `cmp:si`, `lth:rd`, `aor`/`dor` for nouns |
| 9 | `List.sortWith` takes `-1/0/1` | `sort` takes a strict less-than `?` | wrap the ported comparer: `\|=([a=x b=x] =(-1 (cmp a b)))`; `sort` is stable, like `List.sortWith` |
| 10 | `fold f acc xs` gate is `acc -> x -> acc` | `roll` gate is `[x acc]` | swap the sample order |
| 11 | records/DU cases are nominal | molds are structural | add a `%tag` head when two types share a shape and must not mix |
| 12 | `(a, b, c)` ≠ `(a, (b, c))` | both are `[a b c]` | only matters if code distinguishes them; it rarely does |
| 13 | `true` = 1 | `%.y` = **0** | never convert `?` to a number by cast; use `?:(b 1 0)` |
| 14 | exceptions unwind; `finally` runs | crash aborts the whole event | no partial effects; move cleanup into the returned state |
| 15 | lazy `seq`, `Lazy<'T>` | eager; a trap `\|.` re-evaluates | materialize finite seqs as lists; make infinite ones a step gate |

## Output conventions

- Emit `/sur/<name>.hoon` and `/lib/<name>.hoon`; generators only for an F#
  `[<EntryPoint>]`.
- Keep F# names (kebab-cased) on arms and faces so a reviewer can diff the two
  files side by side. Leave a `::  F# <name>` line above an arm only when the
  name had to change.
- Note in the `/lib` header every isomorphism breaker that was accepted rather
  than fixed (e.g. "not isomorphic outside int32").
