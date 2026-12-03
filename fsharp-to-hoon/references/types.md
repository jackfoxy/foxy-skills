# F# types → Hoon molds

All molds go in `/sur/<module>.hoon` inside one `|%` core. F# PascalCase
names become kebab-case: `OrderLine` → `order-line`, case `PaidInFull` →
`%paid-in-full`.

## Numbers

| F# | Mold | Literal | Notes |
|---|---|---|---|
| `int`, `int64`, `bigint` | `@sd` | `--5`, `-5` | arithmetic via `si`: `sum dif pro fra rem abs cmp syn` |
| `uint32`, `uint64`, `byte`, `nativeint` ≥ 0 | `@ud` | `5`, `1.000` | `add sub mul div mod`; **`sub` crashes below 0** |
| `int` known never negative (counts, indices, lengths) | `@ud` | `5` | the common case; document the invariant |
| `float` (`double`) | `@rd` | `.~1.5` | `add:rd sub:rd mul:rd div:rd lth:rd equ:rd sqt:rd` |
| `float32` | `@rs` | `.1.5` | `:rs` arms, same names |
| `decimal` | `@sd` scaled by 10ᵏ | `--12.345` = 12.345 at k=3 | no decimal float in Hoon; `@rq` is binary quad, wrong rounding |
| hex/bit-flag ints | `@ux` | `0xff` | `mix` (xor) `dis` (and) `con` (or) `lsh` `rsh` |
| `char` | `@c` (UTF-32) or `@t` (one UTF-8 char) | `'a'` | F# char is a UTF-16 unit; see Text |
| `bool` | `?` | `%.y` `%.n` / `&` `\|` | `%.y` is 0 |
| `unit` / `()` | `~` | `~` | |

Conversions: `@ud`→`@sd` `(sun:si n)`; `@sd`→`@ud` `(abs:si s)` (check
`(syn:si s)` first: `%.y` = non-negative); `@sd` → `[sign mag]` `(old:si s)`;
`@ud`→`@rd` `(sun:rd n)`; `@sd`→`@rd` `(san:rd s)`; `@rd`→`(unit @sd)`
`(toi:rd x)`.

Signed comparison: `(cmp:si a b)` returns `-1`, `--0`, `--1`. Write a < b as
`=(-1 (cmp:si a b))`.

### Fixed-width semantics

Needed only when the F# code can actually overflow (hashes, checksums,
PRNGs, bit manipulation, `Int32.MaxValue + 1` sentinels).

```hoon
++  u32  |=(a=@ `@ud`(end [0 32] a))          ::  uint32 wrap
::
++  i32
  ::  @sd -> two's-complement 32-bit pattern (F# int bits)
  |=  a=@sd
  ^-  @ud
  ?:  (syn:si a)  (end [0 32] (abs:si a))
  (end [0 32] (sub (bex 32) (end [0 32] (abs:si a))))
::
++  from-i32
  ::  32-bit pattern -> @sd, the inverse of +i32
  |=  a=@ud
  ^-  @sd
  ?:  (lth a (bex 31))  (sun:si a)
  (new:si %.n (sub (bex 32) a))
```

Wrapping add on F# `int`: `(from-i32 (u32 (add (i32 a) (i32 b))))`.
Apply after every operation that can overflow, not just at the end — `*`
and `<<<` overflow differently from `+`.

## Text

| F# | Mold | Use for |
|---|---|---|
| `string` stored, compared, used as a key | `@t` (cord) | fields, map keys, equality |
| `string` being built or scanned | `tape` = `(list @tD)` | interpolation, parsing, slicing |
| `char list` / indexing by character | `(list @c)` via `(tuba tape)` | code-point-exact work |

`(trip cord)` → tape, `(crip tape)` → cord. A tape element is a **byte**,
so `"é"` has length 2 as a tape, 1 as F# string, 1 as `(tuba "é")`. Text
outside the BMP has F# length 2 but one `@c`. If F# code indexes strings
and the input can be non-ASCII, port on `(list @c)` and say where lengths
can differ.

`@tas` only when the F# string is a fixed identifier set (it rejects
uppercase and spaces at parse, not at runtime cast).

## Tuples

`int * string` → `[@sd @t]`. Give faces when the F# code destructures by
position at many sites: `[n=@sd s=@t]`. Triples nest to the right:
`[a b c]` is `[a [b c]]`.

## Records

```fsharp
type Person = { Name: string; Age: int; Email: string option }
```
```hoon
+$  person  [name=@t age=@ud email=(unit @t)]
```

- Field order is layout; keep F# declaration order.
- `p.Name` → `name.p`.
- `{ p with Age = 31 }` → `p(age 31)`; several: `p(age 31, name 'Al')`.
- `[<Struct>]` and `[<CLIMutable>]` change nothing.
- Anonymous record `{| X = 1 |}` → `[x=1]`.
- Two records with the same shape are the same Hoon type. If the F# relies on
  them not mixing, add a tag: `[%person name=@t …]`.

## Single-case unions (wrappers)

```fsharp
type UserId = UserId of int
```

- Documentation only (F# code never confuses it with other ints): `+$  user-id  @ud`.
- Real type safety wanted: `+$  user-id  [%user-id p=@ud]`.

## Discriminated unions

```fsharp
type Shape =
    | Circle of radius: float
    | Rect of width: float * height: float
    | Empty
```
```hoon
+$  shape
  $%  [%circle radius=@rd]
      [%rect width=@rd height=@rd]
      [%empty ~]
  ==
```

- Every `$%` case is a cell headed by a `%term`; nullary cases carry `~`.
- Unnamed fields `of int * string` take Hoon's positional faces `p=@sd q=@t`.
- All-nullary DU (an enum): `+$  color  ?(%red %green %blue)`.
- F# `enum` with explicit values (`Red = 1`): the `?(…)` union plus a
  `?-` arm mapping to the number, only where the number is observed.
- Construct: `[%circle .~2]`, `[%empty ~]`. Match: see functions.md.

## Recursive types

```fsharp
type Expr = Num of int | Add of Expr * Expr
```
```hoon
+$  expr
  $%  [%num n=@sd]
      [%add a=expr b=expr]
  ==
```

Mutually recursive `type … and …` → sibling `+$` arms in the same core.

## Option, Result

| F# | Hoon |
|---|---|
| `'a option`, `'a voption` | `(unit a)`; `None` = `~`, `Some x` = `` `x `` or `[~ x]` |
| `'a option option` | `(unit (unit a))` — distinct, as in F# |
| `Result<'a,'e>` | `(each a e)`; `Ok x` = `[%& x]`, `Error e` = `[%\| e]` |
| `Result` where a reader would expect names | `$%([%ok p=a] [%error p=e])` |
| `Choice<'a,'b>` | `(each a b)` |

Note `each` puts the **success** in `%&`, which is `%.y`.

## Collections

| F# | Mold | Notes |
|---|---|---|
| `'a list` | `(list a)` | same structure: immutable cons list |
| `'a array`, `ResizeArray` | `(list a)` | O(n) index; if indexed updates dominate, `(map @ud a)` |
| `'a seq` (finite) | `(list a)` | eager |
| `'a seq` (infinite) | a step gate `$-(state [a state])` | see functions.md §Laziness |
| `Map<'k,'v>` | `(map k v)` | **hash-ordered** |
| `Map` whose iteration order is observed | `((mop k v) lth)` | `+$  ledger  ((mop @ud entry) lth)` + `++  lon  ((on @ud entry) lth)` |
| `Set<'a>` | `(set a)` | hash-ordered |
| `Map<'k, 'v list>` | `(jar k v)` | |
| `Map<'k, Set<'v>>` | `(jug k v)` | |
| `Dictionary`, `HashSet` | `(map k v)`, `(set a)` | mutations become returned values |
| `'a[,]` (`Array2D`) | `(map [@ud @ud] a)` | |

## Generic types

```fsharp
type Pair<'a> = { Left: 'a; Right: 'a }
type Tree<'a> = Leaf | Node of Tree<'a> * 'a * Tree<'a>
```
```hoon
++  pair
  |$  [item]
  [left=item right=item]
::
++  bin-tree
  ::  not +tree: that name is the stdlib map/set backbone
  |$  [item]
  $@  ~
  [l=(bin-tree item) n=item r=(bin-tree item)]
```

Use as `(pair @ud)`. Mold builders are `++` arms, not `+$`.

Type constraints: `'T : equality` is free (all nouns compare with `=`).
`'T : comparison` → pass a `$-([a a] ?)` less-than gate, as `sort` does.
SRTP / `inline` member constraints → pass the operation gates explicitly
(dictionary passing): `[add=$-([a a] a) zero=a]`.

## Units of measure

Erased at F# runtime, so functionally they are their underlying number. Keep
the unit in the face (`dist-m=@rd`, `dur-s=@rd`) and make conversions
named arms. For enforcement, wrap: `[%m @rd]`.

## Phantom types

Erased too. Use a tagged cell if the phantom guarded a state transition
(`[%validated email=@t]`), otherwise drop it.

## Functions as values

`int -> string` in a record or parameter → `$-(@sd @t)`. Curried
`int -> int -> int` as a value → `$-([@sd @sd] @sd)` (Hoon gates take one
sample; a tuple is the idiom).

## Classes, interfaces, exceptions

See functions.md §Objects. Custom exception types `exception Foo of string`
become a case in the function's error `$%`.
