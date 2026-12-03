# fsharp-to-hoon examples

| File | Status |
|---|---|
| `calc.fsx` | Run with `dotnet fsi calc.fsx` on .NET 10.0.404; output is the vector table in `../references/worked-example.md` |
| `calc/sur/calc.hoon`, `calc/lib/calc.hoon`, `calc/tests/lib/calc.hoon` | **Not yet compiled on a ship.** Every stdlib arm used was checked against `pkg/arvo/sys/hoon.hoon`; run the tests before treating them as verified |

To verify the Hoon side: copy `calc/{sur,lib,tests}` into a desk on a fake
ship, `|commit`, then `-test /=desk=/tests/lib/calc ~`.
