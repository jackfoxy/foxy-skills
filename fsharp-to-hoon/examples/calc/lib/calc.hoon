::  lib/calc: expression evaluator, converted from calc.fsx
::
::  F# `Result<int, EvalError>` is (each @sd eval-error):
::  Ok x -> [%& x], Error e -> [%| e].  `Result.bind` is a
::  `?:  ?=(%| -.r)  r` guard, so the success path stays flat.
::
::  Not isomorphic outside int32: F# wraps on overflow, @sd is a bignum.
::
/-  *calc
|%
::
++  eval
  ::  F# `let rec eval env expr`
  ::
  |=  [=env =expr]
  ^-  (each @sd eval-error)
  ?-    -.expr
      %num  [%& n.expr]
  ::
      %var
    =/  found=(unit @sd)  (~(get by env) v.expr)
    ?~  found  [%| %unbound v.expr]
    [%& u.found]
  ::
      %add  (binary env sum:si a.expr b.expr)
      %mul  (binary env pro:si a.expr b.expr)
  ::
      %div
    =/  x=(each @sd eval-error)  $(expr a.expr)
    ?:  ?=(%| -.x)  x
    =/  y=(each @sd eval-error)  $(expr b.expr)
    ?:  ?=(%| -.y)  y
    ?:  =(--0 p.y)  [%| %div-by-zero ~]
    ::  fra:si truncates toward zero, as F# `/` on int does
    [%& (fra:si p.x p.y)]
  ::
      %let
    =/  v=(each @sd eval-error)  $(expr value.expr)
    ?:  ?=(%| -.v)  v
    $(env (~(put by env) name.expr p.v), expr body.expr)
  ==
::
++  binary
  ::  F# `and binary env op a b`: sibling arm = mutual recursion
  ::
  |=  [=env op=$-([@sd @sd] @sd) a=expr b=expr]
  ^-  (each @sd eval-error)
  =/  x=(each @sd eval-error)  (eval env a)
  ?:  ?=(%| -.x)  x
  =/  y=(each @sd eval-error)  (eval env b)
  ?:  ?=(%| -.y)  y
  [%& (op p.x p.y)]
--
