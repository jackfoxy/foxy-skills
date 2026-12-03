# F# syntax and functions → Hoon gates, arms, cores

All emitted Hoon follows [hoon-style-guide](../../hoon-style-guide/SKILL.md):
kebab names, 80 columns, `^-` on every gate, `=/` steps over nesting,
`cury`/`cork` where shorter than a `|=`.

## Modules → cores

```fsharp
module Geometry
let pi = 3.14159
let area r = pi * r * r
module Internal =
    let twice x = 2.0 * x
```
```hoon
::  /lib/geometry.hoon
/-  *geometry
|%
++  pi  .~3.14159
::
++  area
  |=  r=@rd
  ^-  @rd
  (mul:rd pi (mul:rd r r))
::
++  internal
  |%
  ++  twice  |=(x=@rd `@rd`(mul:rd .~2 x))
  --
--
```

- Call `twice:internal`; from another file `/+  geometry` then `area:geometry`,
  or `/+  *geometry` to call `area` bare (= F# `open`).
- A `let` value with no parameters is an arm computed on each call. If it is
  expensive and F# computes it once, add `~+` (memoize) inside the arm.
- `private`/`internal` have no Hoon equivalent; group under `::  +|  %private`.
- `[<AutoOpen>]` → the importer uses `/+  *name`.
- `.fsi` signature → the `^-` casts are the signature.

## Functions → gates

| F# | Hoon |
|---|---|
| `let f x = e` | `++  f  \|=  x=@ud  ^-  @ud  e` |
| `let f x y = e` (curried) | `\|=  [x=@ud y=@ud]` — call `(f 1 2)` |
| `f a` partially applied | `(cury f a)` (binds head), `(curr f b)` (binds tail) |
| function returning a function on purpose | gate returning a gate: `\|=  x=@  \|=  y=@  …` |
| `fun x -> x * 2` | `\|=(x=@ud (mul x 2))` or `(cury mul 2)` |
| `fun () -> e` (thunk) | trap `\|.(e)`; run with `$:t` or `(t)` |
| `id`, `fst`, `snd` | `same`, `head`, `tail` |
| `f >> g` | `(cork f g)` |
| `f << g` | `(corl f g)` |
| `x \|> f \|> g` | `(g (f x))`, or a `=/` per stage when long |
| `ignore x` | drop it; Hoon has no effects to keep |
| `let inline` | plain arm; inlining is not observable |

Pipelines: one `=/` per `|>` stage, each typed, beats a deep nest and avoids
the wet-gate `fuse-loop` described in the style guide.

```fsharp
let total orders =
    orders
    |> List.filter (fun o -> o.Paid)
    |> List.map (fun o -> o.Amount)
    |> List.sum
```
```hoon
++  total
  |=  orders=(list order)
  ^-  @ud
  =/  paid=(list order)  (skim orders |=(o=order paid.o))
  =/  amounts=(list @ud)  (turn paid |=(o=order amount.o))
  (roll amounts add)
```

## Bindings

| F# | Hoon |
|---|---|
| `let x = e` | `=/  x  e`, typed: `=/  x=@ud  e` |
| `let (a, b) = pair` | `=/  [a=@ud b=@t]  pair` |
| `let { Name = n } = p` | `=/  n  name.p` |
| shadowing `let x = x + 1` | `=.  x  +(x)` when the type is the same, else a new `=/` |
| `let mutable x = 0` … `x <- x + 1` | `=.  x  +(x)` |
| `use r = …` | no disposables; drop |

## Conditionals

| F# | Hoon |
|---|---|
| `if c then a else b` | `?:  c  a  b` |
| `if not c then a else b` | `?.  c  a  b` |
| `&&` / `\|\|` / `not` | `&(a b)` / `\|(a b)` / `!a` — short-circuit like F# |
| `if c then failwith "m"` (guard) | `?<  c` / `?>  c`, or `~\|  "m"  ?>  !c` |

## Pattern matching

| F# pattern | Hoon |
|---|---|
| complete match on a DU | `?-  -.x` — non-exhaustive is a compile **error** (F#: warning FS0025) |
| match with `\| _ ->` | `?+  -.x  default` |
| constants `\| 0 -> \| 1 ->` | `?+  n  default  %0  …  %1  …  ==` |
| `None` / `Some v` | `?~  o  none  (use u.o)` |
| `[]` / `x :: rest` | `?~  xs  empty  (use i.xs t.xs)` |
| `[a; b]` exactly two | `?:  ?=([* * ~] xs)  … i.xs i.t.xs` |
| at least three | `?.  ?=([* * * *] xs)  short  …` |
| `Ok v` / `Error e` | `?:  ?=(%\| -.r)  (fail p.r)  (succeed p.r)` |
| `when` guard | `?:` inside the branch |
| `\| A \| B -> e` (or-pattern) | one arm `?(%a %b)  e` |
| `as` binding | the face already names it |
| tuple of two DUs | `?-` on one, nested `?-`/`?:` on the other |
| record pattern `{ Age = 0 }` | `?:  =(0 age.p)` |
| type test `:? string as s` | `?@`/`?^`/`?=(mold x)` — only for `obj`-typed code, which should be redesigned |

DU match, F# then Hoon:

```fsharp
let area = function
    | Circle r -> Math.PI * r * r
    | Rect (w, h) -> w * h
    | Empty -> 0.0
```
```hoon
++  area
  |=  s=shape
  ^-  @rd
  ?-  -.s
    %circle  (mul:rd pi (mul:rd radius.s radius.s))
    %rect    (mul:rd width.s height.s)
    %empty   .~0
  ==
```

After `?-  -.s`, each branch sees `s` narrowed to its case, so the case's
faces resolve.

Narrowing pitfall: a `?~`/`?=` narrows the tested wing *and its parents* for
the rest of the branch; writing a wider value back with `=.` then fails with
`nest-fail`. Copy the slot to a local and test the copy (style guide
§Type narrowing).

## Active patterns

| F# | Hoon |
|---|---|
| `(\|Even\|Odd\|)` | arm returning `?(%even %odd)`, then `?-  (parity n)` |
| `(\|Int\|_\|)` partial | arm returning `(unit @sd)`, then `?~` |
| parameterized `(\|DivBy\|_\|) d n` | gate `\|=  [d=@ud n=@ud]  ^-  (unit @ud)` |

## Recursion and loops

| F# | Hoon |
|---|---|
| `let rec f x = … f y …` | inside the gate: `$(x y)` |
| inner `let rec loop acc xs` | `=/  acc  init` then `\|-` trap, recurse with `$(acc …, xs t.xs)` |
| recursion on two fields of a tree | bind each `$(…)` to a typed `=/` before combining |
| `for i in 0 .. n-1 do` | `(turn (gulf 0 (dec n)) f)` — guard `n=0`, `(dec 0)` crashes — or `\|-` with a counter |
| `while` with mutable state | `\|-` whose sample is the state; exit with the result |
| `for x in xs do acc <- …` | `(roll xs \|=([x=@ud acc=@ud] …))` (element first) |

A `$(…)` in tail position runs in constant stack in Vere; an accumulator
loop is safe for long lists, as in F#.

## Errors

| F# | Hoon |
|---|---|
| `failwith msg`, `invalidArg`, `raise` on a broken invariant | `~\|  "msg {<value>}"  !!` |
| function that throws on bad input the caller handles | return `(each a error)` or `(unit a)` |
| `try f x with _ -> d` around a crash-only callee | `=/  r  (mule \|.((f x)))` then `?:  ?=(%\| -.r)  d  p.r` |
| `try … finally` | no unwinding; state is returned, so cleanup is not needed |
| custom exception hierarchy | one error `$%` with a case per exception |

`mule` costs a virtualized Nock run; use it at a boundary, not per element.
In a Gall agent, an uncaught crash rejects the whole event (no state change).

## Computation expressions

| F# CE | Hoon |
|---|---|
| `option { let! a = f x; let! b = g a; return b }` | flat `?~` guard per `let!` |
| `result { … }` / `Result.bind` chain | flat `?:  ?=(%\| -.r)  r` guard per `let!` |
| `seq { for x in xs do if p x then yield f x }` | `(turn (skim xs p) f)` or `(murn xs …)` |
| `list { … yield! … }` | `(zing (turn …))` |
| `async` / `task` | not portable as code: becomes a Gall poke/card round-trip or a thread (`;<` in strandio); keep the pure core synchronous |
| `state { }` (custom) | `=^` threading: `=^  out  state  (step in state)` |
| `query { }` | the List-function equivalent |

The guard style, from the worked example:

```hoon
=/  x=(each @sd eval-error)  (eval env a)
?:  ?=(%| -.x)  x
=/  y=(each @sd eval-error)  (eval env b)
?:  ?=(%| -.y)  y
[%& (op p.x p.y)]
```

The narrowed `x` (`[%| p=eval-error]`) nests in any `(each _ eval-error)`, so
the early return type-checks without rebuilding the error.

## Generic functions

| F# | Hoon |
|---|---|
| `let swap (a, b) = (b, a)` | wet gate `\|*  [a=* b=*]  [b a]` |
| `let firstOr d xs` with `'T` | mold-parameterized builder (below) — dry checking, one instance per type |
| `'T : comparison` | take a `$-([a a] ?)` less-than gate |
| SRTP (`inline` + `(+)`) | take the operation gates in the sample |

```hoon
++  first-or
  |*  a=mold
  |=  [d=a xs=(list a)]
  ^-  a
  ?~  xs  d
  i.xs
::  ((first-or @ud) 0 ~[4 5])  ->  4
```

Prefer the mold builder: errors appear at the definition, not at each call.
Wet-gate rules from the style guide apply: no `$` inside a composed chain;
cast wet products with a typed `=/`.

## Laziness

| F# | Hoon |
|---|---|
| `lazy e`, `Lazy<'T>` | trap `\|.(e)` — **re-evaluates** each run; use `~+` inside if cost matters |
| `Seq.initInfinite f \|> Seq.take n` | `(turn (gulf 0 (dec n)) f)` |
| `Seq.unfold step s` (infinite) | step gate `$-(state [item state])` driven by `\|-` with a count |
| `Seq.takeWhile` over a generator | `\|-` that stops on the predicate |
| `Seq.cache` | materialize to a list once |

## Objects

| F# | Hoon |
|---|---|
| class with constructor args + methods | door `\|_  [args]`; call `~(method door args)` |
| method that mutates a field | arm returning the updated door: `..arm(field new)`; from inside a gate arm `+>.$(field new)` |
| several methods called on one instance | `=/  acct  ~(. account-door state)` then `(deposit:acct 5)` |
| interface | record of gates: `+$  shape-ops  [area=$-(shape @rd) name=$-(shape @t)]` |
| object expression `{ new IFoo with … }` | build that record |
| inheritance / virtual override | composition: the record of gates, with defaults filled from a base record |
| static members | arms of the module core |
| properties `member _.X = …` | arm of the door |

```fsharp
type Counter(start: int) =
    let mutable n = start
    member _.Incr() = n <- n + 1
    member _.Value = n
```
```hoon
++  counter
  |_  n=@ud
  ++  incr   ..incr(n +(n))
  ++  value  n
  --
::  =/  c  ~(. counter 5)
::  =.  c  incr:c
::  value:c  ->  6
```

Mutation is visible in F# through every reference to the object; in Hoon only
the returned door has the new value. When F# shares a mutable object between
holders, the port must thread the one value through all of them, which is
usually a sign the state belongs in the Gall agent.

## Text and formatting

| F# | Hoon |
|---|---|
| `$"x={x}"`, `sprintf "x=%d" x` | `"x={(a-co:co x)}"` (tape); `{<x>}` pretty-prints any noun, use for debug only |
| `string n` (int ≥ 0) | `(a-co:co n)` → tape, no thousands dots |
| `string n` (negative possible) | `?:((syn:si n) (a-co:co (abs:si n)) ['-' (a-co:co (abs:si n))])` |
| `int s` / `Int32.Parse` | `(rash s dem)` crashes on bad input; `(rush s dem)` → unit |
| `printfn` | `~&` for debug only; real output is the generator's or agent's product |

More string functions: stdlib-map.md §String.

## Effects at the boundary

| F# | Hoon |
|---|---|
| `DateTime.UtcNow` | `now.bowl` passed in as an argument |
| `Random()` | `=/  rng  ~(. og eny)`; `(rad:rng n)` is a value below n, `(rads:rng n)` the next generator |
| `File.ReadAllText` | Clay scry (`.^`) in the agent or generator; pass the text in |
| `HttpClient` | Iris card / thread |
| `Console.ReadLine` | `%ask` generator |

Pass these values into the pure `/lib` arms so the core stays testable, the
same split [urbit-port-paradigm](../../urbit-port-paradigm/SKILL.md) uses.
