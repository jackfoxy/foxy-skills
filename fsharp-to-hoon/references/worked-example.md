# Worked example: recursive evaluator

Source: [../examples/calc.fsx](../examples/calc.fsx) (runs under `dotnet fsi`).
Target: [../examples/calc/](../examples/calc/) — `sur/calc.hoon`,
`lib/calc.hoon`, `tests/lib/calc.hoon`.

Exercises: recursive DU, nullary DU case, named and unnamed DU fields,
`Result` with `bind`/`map`, `Map` lookup and update, `let rec … and`
mutual recursion, higher-order operator arguments, signed division.

## Types

| F# | Hoon | Decision |
|---|---|---|
| `Num of int` | `[%num n=@sd]` | `int` can be negative → `@sd` |
| `Var of string` | `[%var v=@t]` | arbitrary text, not an identifier set → `@t`, not `@tas` |
| `Add of Expr * Expr` | `[%add a=expr b=expr]` | unnamed tuple fields get names that read well |
| `Let of name: string * value: Expr * body: Expr` | `[%let name=@t value=expr body=expr]` | F# field names kept |
| `DivByZero` | `[%div-by-zero ~]` | nullary case in a `$%` carries `~` |
| `Map<string, int>` | `+$  env  (map @t @sd)` | iteration never observed → `map`, not `mop` |
| `Result<int, EvalError>` | `(each @sd eval-error)` | |

## Functions

| F# | Hoon |
|---|---|
| `match expr with` (complete) | `?-  -.expr` |
| `Map.tryFind` + `match Some/None` | `(~(get by env) v.expr)` + `?~` |
| `Ok n` / `Error (Unbound v)` | `[%& n.expr]` / `[%\| %unbound v.expr]` |
| `eval env a \|> Result.bind (fun x -> …)` | `=/  x=(each …)  $(expr a.expr)` + `?:  ?=(%\| -.x)  x` |
| `eval (Map.add name v env) body` | `$(env (~(put by env) name.expr p.v), expr body.expr)` |
| `binary env (+) a b` | `(binary env sum:si a.expr b.expr)` |
| `(+)`, `(*)`, `/` on int | `sum:si`, `pro:si`, `fra:si` |
| `let rec eval … and binary …` | sibling arms `++  eval`, `++  binary` |

`binary` stays an arm because it has two callers (style guide §4).

## Vectors

From `dotnet fsi examples/calc.fsx` (.NET 10.0.404):

| case | F# | Hoon expected |
|---|---|---|
| num | `Ok 7` | `[%& --7]` |
| add-neg | `Ok -3` | `[%& -3]` |
| mul | `Ok -12` | `[%& -12]` |
| div-trunc `-7 / 2` | `Ok -3` | `[%& -3]` — `fra:si` truncates toward zero |
| div-zero | `Error DivByZero` | `[%\| %div-by-zero ~]` |
| unbound | `Error (Unbound "x")` | `[%\| %unbound 'x']` |
| let | `Ok 36` | `[%& --36]` |
| shadow | `Ok 2` | `[%& --2]` — `put` overwrites, as `Map.add` does |

## Accepted gap

F# `int` arithmetic wraps at 2³¹; `@sd` does not. Recorded in the
`lib/calc.hoon` header rather than masked, because the F# behavior there
is an accident, not a requirement. If it were required, wrap each
`sum:si`/`pro:si` with types.md §Fixed-width.
