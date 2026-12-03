# FSharp.Core functions → Hoon stdlib

`—` means no stdlib equivalent; the right column gives the shortest correct
form. Gate argument order differs from F# in several rows; it is called out.

## List / Array / Seq

| F# | Hoon | Notes |
|---|---|---|
| `[]`, `[1; 2]`, `x :: xs` | `~`, `~[1 2]`, `[x xs]` | |
| `List.length` | `(lent xs)` | |
| `List.head` / `List.tail` | `i.xs` / `t.xs` after `?~` | `(snag 0 xs)` crashes on `~` like F# |
| `List.tryHead` | `?~(xs ~ `i.xs)` | |
| `List.last` | `(rear xs)` | crashes on `~` |
| `List.item i`, `xs[i]` | `(snag i xs)` | crashes out of range like F# |
| `List.tryItem` | `?:((lth i (lent xs)) `(snag i xs) ~)` | |
| `List.map f` | `(turn xs f)` | |
| `List.mapi f` | `\|-` with an index, or `(turn (gulf 0 (dec (lent xs))) …)` | |
| `List.filter p` | `(skim xs p)` | `skip` is the **negation** |
| `List.choose f` | `(murn xs f)` | `f` returns `unit` |
| `List.partition p` | `(skid xs p)` | product `[p=yes q=no]` |
| `List.collect f` | `(zing (turn xs f))` | |
| `List.fold f s xs` | `(roll xs \|=([x=t acc=s] …))` | `roll` starts from the sample's bunt; to start from `s`, `\|=([x=t acc=_s] …)` |
| `List.foldBack f xs s` | `(reel xs \|=([x=t acc=_s] …))` | |
| `List.reduce` | `(roll t.xs \|=([x=t acc=_i.xs] …))` after `?~` | |
| `List.sum` / `max` / `min` (`@ud`) | `(roll xs add)` / `(roll xs max)` / `(roll t.xs min)` from `i.xs` | `min` from bunt 0 is wrong |
| `List.exists p` / `forall p` | `(lien xs p)` / `(levy xs p)` | |
| `List.contains x` | `(lien xs (cury test x))` | `test` is noun equality |
| `List.tryFind p` | `=/  hits  (skim xs p)  ?~(hits ~ `i.hits)` | stdlib `+find` is **sublist search**, not this |
| `List.find p` | as above, then `need` | |
| `List.tryFindIndex` | `\|-` with counter | `(find ~[x] xs)` for equality only |
| `List.rev` | `(flop xs)` | |
| `xs @ ys`, `List.append` | `(weld xs ys)` | |
| `List.concat` | `(zing xss)` | |
| `List.take n` / `List.truncate n` | `(scag n xs)` | `scag` never crashes; `List.take` does when short |
| `List.skip n` | `(slag n xs)` | same caveat |
| `List.sub`/slice `xs[a..b]` | `(swag [a +((sub b a))] xs)` | |
| `List.replicate n x` | `(reap n x)` | |
| `List.init n f` | `?:(=(0 n) ~ (turn (gulf 0 (dec n)) f))` | |
| `[a .. b]` | `(gulf a b)` | |
| `List.sort` (`@ud`) | `(sort xs lth)` | stable |
| `List.sortBy f` | `(sort xs \|=([a=t b=t] (lth (f a) (f b))))` | |
| `List.sortDescending` | `(sort xs gth)` | |
| `List.distinct` | — order-preserving fold with a `set` of seen | `~(tap in (silt xs))` loses order |
| `List.groupBy f` | `(roll xs \|=([x=t j=(jar k t)] (~(add ja j) (f x) x)))` | groups reversed vs F#; `flop` each, and keys are hash-ordered |
| `List.countBy` | fold into `(map k @ud)` with `~(gut by m)` | |
| `List.zip` | `\|-` over both | crash on unequal lengths to match F# |
| `List.pairwise`, `windowed`, `chunkBySize` | `\|-` | |
| `List.indexed` | `\|-` building `[i x]` | |
| `List.isEmpty` | `=(~ xs)` | does not narrow `xs` |
| `Array.set` / `Array.copy` | `(snap xs i v)` / the value itself | |
| `Seq.*` | the `List.*` row | eager |

## Map

| F# | Hoon | Notes |
|---|---|---|
| `Map.empty` | `~` or `*(map k v)` | |
| `Map.ofList` | `(malt kvs)` | |
| `Map.toList` | `~(tap by m)` | **hash order**; F# is key order |
| `Map.add k v` | `(~(put by m) k v)` | |
| `Map.find k` | `(~(got by m) k)` | crashes when missing |
| `Map.tryFind k` | `(~(get by m) k)` | |
| `Map.tryFind … \|> Option.defaultValue d` | `(~(gut by m) k d)` | |
| `Map.containsKey` | `(~(has by m) k)` | |
| `Map.remove` | `(~(del by m) k)` | |
| `Map.count` | `~(wyt by m)` | |
| `Map.map f` (`k -> v -> v'`) | `(~(urn by m) \|=([k=key v=val] …))` | `~(run by m)` when `f` ignores the key |
| `Map.filter p` | `(malt (skim ~(tap by m) p))` | |
| `Map.fold f s` | `(~(rep by m) \|=([[k=key v=val] acc=_s] …))` | hash order: only for order-independent folds |
| `Map.change k f` | `get`, then `put` or `del` | |
| union, right wins | `(~(uni by a) b)` | `b` wins on collision |
| `Map.keys` / `values` | `~(key by m)` (a set) / `~(val by m)` (a list) | |
| ordered iteration, `Map.minKeyValue` | `mop`: `(tap:lon m)`, `(pry:lon m)`, `(ram:lon m)` | see hoon-data-structures |

## Set

| F# | Hoon |
|---|---|
| `Set.ofList` / `Set.toList` | `(silt xs)` / `~(tap in s)` (hash order) |
| `Set.add` / `remove` / `contains` | `(~(put in s) x)` / `(~(del in s) x)` / `(~(has in s) x)` |
| `Set.union` / `intersect` / `difference` | `(~(uni in a) b)` / `(~(int in a) b)` / `(~(dif in a) b)` |
| `Set.count` | `~(wyt in s)` |
| `Set.map` | `(~(run in s) f)` |
| `Set.isSubset a b` | `=(a (~(int in a) b))` |

## Option

| F# | Hoon |
|---|---|
| `Option.map f` | `(bind o f)` |
| `Option.bind f` | `(biff o f)` |
| `Option.defaultValue d` | `(fall o d)` |
| `Option.get` / `.Value` | `(need o)` |
| `Option.isSome` / `isNone` | `?=(^ o)` / `=(~ o)` |
| `Option.toList` | `(drop o)` |
| `Option.filter p` | `?~(o ~ ?:((p u.o) o ~))` |
| `Option.orElse b` | `?~(o b o)` |
| `List.choose id` | `(murn xs same)` |

## Result

No `each` combinators in stdlib. Use the guard form (functions.md
§Computation expressions) or these one-liners:

| F# | Hoon |
|---|---|
| `Result.map f r` | `?:(?=(%\| -.r) r [%& (f p.r)])` |
| `Result.mapError f r` | `?:(?=(%& -.r) r [%\| (f p.r)])` |
| `Result.bind f r` | `?:(?=(%\| -.r) r (f p.r))` |
| `Result.defaultValue d` | `?:(?=(%& -.r) p.r d)` |
| `Result.isOk` | `?=(%& -.r)` |

## String

Cord `@t` = `c`, tape = `t`.

| F# | Hoon |
|---|---|
| `s1 + s2` | `(cat 3 c1 c2)` / `(weld t1 t2)` |
| `String.concat sep xs` | `(crip (zing (join (trip sep) (turn xs trip))))` |
| `String.length` | `(met 3 c)` bytes; `(lent (tuba (trip c)))` code points |
| `s.ToUpper()` / `ToLower()` | `(cuss t)` / `(cass t)` — ASCII only, like `ToUpperInvariant` on ASCII |
| `s.StartsWith p` | `=(p (scag (lent p) t))` |
| `s.EndsWith p` | `=(p (slag (sub (lent t) (lent p)) t))` after a length guard |
| `s.Contains p` | `?=(^ (find p t))` |
| `s.IndexOf p` | `(find p t)` → `(unit @ud)` |
| `s.Substring(i, n)` | `(swag [i n] t)` |
| `s.Replace(a, b)` | `\|-` or a parser: hoon-parsing |
| `s.Split ','` | parser: `(rash c (more com (star ;~(less com prn))))` — see hoon-parsing |
| `s.Trim()` | parser, or `\|-` dropping `' '` from both ends |
| `String.IsNullOrEmpty` | `=(%$ c)` / `=(~ t)` — no null |
| `String.replicate n s` | `(zing (reap n t))` |
| `string x` / `sprintf` | functions.md §Text and formatting |

## Numeric

| F# | Hoon |
|---|---|
| `abs` (int) | `(abs:si s)` gives `@ud`; `(sun:si (abs:si s))` keeps `@sd` |
| `sign` | `(cmp:si s --0)` |
| `pown b e` | `(pow b e)` (`@ud`) |
| `sqrt` | `(sqt:rd x)` |
| `max` / `min` (`@ud`) | `(max a b)` / `(min a b)` |
| `int x` (float → int, truncate) | `(need (~(toi rd %z) x))` |
| `float n` | `(sun:rd n)` / `(san:rd s)` |
| `x % m` for `@ud` | `(mod x m)` |
| `x <<< n`, `>>>`, `&&&`, `\|\|\|`, `^^^` | `(lsh [0 n] x)`, `(rsh [0 n] x)`, `(dis a b)`, `(con a b)`, `(mix a b)` — then mask, types.md §Fixed-width |
| `hash x` | no equivalent; `(mug x)` differs. Port only if the value is never observed |
