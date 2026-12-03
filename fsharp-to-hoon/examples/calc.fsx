// Source side of the worked conversion in ../references/worked-example.md.
// Run: dotnet fsi fsharp-to-hoon/examples/calc.fsx
// Prints the test vectors that examples/calc/tests/lib/calc.hoon asserts.

type Expr =
    | Num of int
    | Var of string
    | Add of Expr * Expr
    | Mul of Expr * Expr
    | Div of Expr * Expr
    | Let of name: string * value: Expr * body: Expr

type EvalError =
    | Unbound of string
    | DivByZero

let rec eval (env: Map<string, int>) (expr: Expr) : Result<int, EvalError> =
    match expr with
    | Num n -> Ok n
    | Var v ->
        match Map.tryFind v env with
        | Some n -> Ok n
        | None -> Error(Unbound v)
    | Add(a, b) -> binary env (+) a b
    | Mul(a, b) -> binary env (*) a b
    | Div(a, b) ->
        eval env a
        |> Result.bind (fun x ->
            eval env b
            |> Result.bind (fun y -> if y = 0 then Error DivByZero else Ok(x / y)))
    | Let(name, value, body) ->
        eval env value
        |> Result.bind (fun v -> eval (Map.add name v env) body)

and binary env op a b =
    eval env a
    |> Result.bind (fun x -> eval env b |> Result.map (fun y -> op x y))

let cases =
    [ "num", Num 7
      "add-neg", Add(Num 2, Num -5)
      "mul", Mul(Num -3, Num 4)
      "div-trunc", Div(Num -7, Num 2)
      "div-zero", Div(Num 1, Num 0)
      "unbound", Var "x"
      "let", Let("x", Num 6, Mul(Var "x", Var "x"))
      "shadow", Let("x", Num 1, Let("x", Num 2, Var "x")) ]

for name, e in cases do
    printfn "%-10s %A" name (eval Map.empty e)
