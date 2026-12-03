::  tests/lib/calc: the vectors printed by calc.fsx
::
/-  *calc
/+  *test, *calc
|%
++  ok   |=(n=@sd `(each @sd eval-error)`[%& n])
++  err  |=(e=eval-error `(each @sd eval-error)`[%| e])
::
++  test-num
  (expect-eq !>((ok --7)) !>((eval ~ [%num --7])))
::
++  test-add-neg
  (expect-eq !>((ok -3)) !>((eval ~ [%add [%num --2] [%num -5]])))
::
++  test-mul
  (expect-eq !>((ok -12)) !>((eval ~ [%mul [%num -3] [%num --4]])))
::
++  test-div-trunc
  (expect-eq !>((ok -3)) !>((eval ~ [%div [%num -7] [%num --2]])))
::
++  test-div-zero
  %+  expect-eq
    !>((err [%div-by-zero ~]))
  !>((eval ~ [%div [%num --1] [%num --0]]))
::
++  test-unbound
  (expect-eq !>((err [%unbound 'x'])) !>((eval ~ [%var 'x'])))
::
++  test-let
  %+  expect-eq
    !>((ok --36))
  !>((eval ~ [%let 'x' [%num --6] [%mul [%var 'x'] [%var 'x']]]))
::
++  test-shadow
  %+  expect-eq
    !>((ok --2))
  !>((eval ~ [%let 'x' [%num --1] [%let 'x' [%num --2] [%var 'x']]]))
--
