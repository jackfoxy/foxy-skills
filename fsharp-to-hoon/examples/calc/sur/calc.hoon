::  sur/calc: molds for the calc evaluator, converted from calc.fsx
::
|%
::  F# `Expr` DU; `int` -> @sd, `string` -> @t
::
+$  expr
  $%  [%num n=@sd]
      [%var v=@t]
      [%add a=expr b=expr]
      [%mul a=expr b=expr]
      [%div a=expr b=expr]
      [%let name=@t value=expr body=expr]
  ==
::  F# `EvalError`; the nullary case carries ~ so $% can tag it
::
+$  eval-error
  $%  [%unbound v=@t]
      [%div-by-zero ~]
  ==
::  F# `Map<string, int>`
::
+$  env  (map @t @sd)
--
