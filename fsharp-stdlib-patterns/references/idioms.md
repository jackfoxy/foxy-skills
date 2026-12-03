# Composition and pipeline idioms

## Pipe discipline

```fsharp
// Good: data flows down, one transformation per line
let summary =
    orders
    |> List.filter (fun o -> o.Status = Shipped)
    |> List.groupBy (fun o -> o.Region)
    |> List.map (fun (region, os) -> region, os |> List.sumBy revenue)
    |> Map.ofList

// Bad: nested calls read inside-out
let summary = Map.ofList (List.map (fun (r, os) -> r, List.sumBy revenue os) (List.groupBy ...))
```

Rules that hold up in practice:

- **One stage per line**, aligned `|>` at the same indentation.
- **Never more than one lambda per line.** A two-line lambda gets a name.
- `<|` exists to remove parentheses — `printfn "%A" <| expensive ()` — but reads worse than parens for most people. Use sparingly.
- **Don't mix `|>` and `<|` in one expression.** `a |> f <| b` is legal and unreadable.
- `||>` / `|||>` splat a tuple into a curried function: `(acc, xs) ||> List.fold step`. Handy for `fold` where the seed and collection are already paired.

```fsharp
// ||> reads well with fold's awkward argument order
(Map.empty, rows) ||> List.fold (fun m r -> Map.add r.Id r m)
```

## Partial application

FSharp.Core's **function-first, data-last** convention exists so every function partially applies into a pipeline.

```fsharp
let addTax rate amount = amount * (1m + rate)
let withVat = addTax 0.20m                 // decimal -> decimal
prices |> List.map withVat

// Your own functions should follow the same order
let replace (target: string) (replacement: string) (s: string) = s.Replace(target, replacement)
let normalizeSpaces = replace " " "_"      // pipes
// NOT: let replace (s: string) target replacement = ...   // cannot partially apply usefully
```

Argument-order rule: **configuration first, subject last.** The thing being transformed is the final parameter.

```fsharp
// Compose specialized functions from general ones
let clamp lo hi x = max lo (min hi x)
let clampByte = clamp 0 255
let percent = clamp 0.0 100.0
```

## Composition vs piping

```fsharp
// >> builds a new function; |> applies one now
let slugify = String.toLowerInvariant >> replace " " "-" >> replace "_" "-"
titles |> List.map slugify

// Equivalent, but allocates a lambda per call site and repeats the plumbing
titles |> List.map (fun t -> t |> String.toLowerInvariant |> replace " " "-")
```

Use `>>` when you are **naming a reusable transformation**; use `|>` when you are **processing a value now**. Composing more than three or four functions with `>>` becomes hard to debug — there is nowhere to put a `printfn`.

```fsharp
// Debugging a pipeline: a tap function beats breaking the chain apart
let tap f x = f x; x
xs
|> List.map step1
|> tap (printfn "after step1: %A")
|> List.map step2
```

## The limits of point-free style

```fsharp
// Clever
let countWords = String.split ' ' >> Array.filter (not << String.IsNullOrEmpty) >> Array.length

// Clearer
let countWords (s: string) =
    s.Split ' '
    |> Array.filter (String.IsNullOrEmpty >> not)
    |> Array.length
```

Point-free fails in F# for concrete reasons, not taste:

- **Value restriction.** `let f = List.map` won't generalize; you need `let f xs = List.map xs` or an annotation.
- **Inference degrades.** A point-free definition often infers a narrower type than the explicit one, and the error appears at the *call site*.
- **No place for a breakpoint or a `printfn`.**
- **SRTP/`inline` functions resist composition** — `let add = (+)` loses genericity.

Rule: point-free for two or three well-known stages; named parameters otherwise.

## Shim modules over .NET APIs

F# modules are open for extension — adding to `String`, `List`, `Map` is normal practice, not a hack.

```fsharp
module String =
    let split (sep: char) (s: string) = s.Split sep
    let trim (s: string) = s.Trim()
    let isBlank s = System.String.IsNullOrWhiteSpace s
    let tryParseInt (s: string) =
        match System.Int32.TryParse s with
        | true, v -> Some v
        | _ -> None

module Map =
    let union a b = Map.fold (fun acc k v -> Map.add k v acc) a b

module Result =
    let ofOption e = function Some v -> Ok v | None -> Error e
```

Conventions: keep the FSharp.Core argument order (subject last), put shims in one `Prelude.fs` compiled early, and mark it `[<AutoOpen>]` only if the project genuinely wants it everywhere.

```fsharp
[<AutoOpen>]
module Prelude =
    let inline (|?) opt fallback = Option.defaultValue fallback opt
    let tap f x = f x; x
```

## Custom operators

The **first character** determines precedence and whether the operator is prefix or infix.

```fsharp
let (>=>) f g x = f x |> Result.bind g        // Kleisli composition
let (<!>) f x = Option.map f x                // map
let (<*>) f x = Option.apply f x              // apply
let (|?) opt d = Option.defaultValue d opt    // default

// Reads well for a specific, repeated shape
let loadUser = fetchRow >=> parseRow >=> validate
let name = tryLookup "name" |? "anonymous"
```

Guidance: define an operator only when the shape appears **many** times in one module and the symbol is already conventional in the F#/FP community (`>=>`, `<!>`, `<*>`, `|?`). A bespoke `@@@` costs every reader more than it saves the writer. Prefer named functions in public APIs; keep operators internal.

## Active patterns as composable vocabulary

```fsharp
let (|Int|_|) (s: string) =
    match System.Int32.TryParse s with true, v -> Some v | _ -> None

let (|Blank|_|) s = if System.String.IsNullOrWhiteSpace s then Some () else None

let (|Prefixed|_|) (prefix: string) (s: string) =
    if s.StartsWith(prefix, System.StringComparison.Ordinal)
    then Some (s.Substring prefix.Length) else None

// They compose inside a single match, which `if/elif` chains cannot do readably
let classify line =
    match line with
    | Blank -> Skip
    | Prefixed "#" rest -> Comment rest
    | Prefixed "+" (Int n) -> Increment n
    | Int n -> Literal n
    | other -> Unknown other
```

`[F# 9]` a partial active pattern may return `bool` instead of `unit option`:

```fsharp
let (|CaseInsensitive|_|) (pattern: string) (value: string) =
    System.String.Equals(value, pattern, System.StringComparison.OrdinalIgnoreCase)
```

Use `[<return: Struct>]` on a partial active pattern (F# 6+) to avoid an `option` allocation per match in hot code.

## Making the shape obvious

```fsharp
// Tuple soup — what is what?
let process (data: (string * int * bool * float) list) = ...

// Named shape
type Row = { Name: string; Count: int; Active: bool; Score: float }
let process (rows: Row list) = ...

// Boolean parameter hides intent at the call site
connect "host" true false          // ...true what? false what?

// DU parameters are self-documenting
type Tls = Tls | Plaintext
type Retry = Retry of int | NoRetry
connect "host" Tls (Retry 3)
```

Rule of thumb: tuples up to three elements and locally scoped; records past that or when the shape crosses a function boundary. Single-case DUs (`type OrderId = OrderId of string`) stop the classic bug of passing a `userId` where an `orderId` belongs.

## Threading state without mutation

```fsharp
// fold carries state
let (total, maxSeen) =
    xs |> List.fold (fun (sum, mx) x -> sum + x, max mx x) (0, Int32.MinValue)

// mapFold transforms AND carries state in one pass
let numbered, nextId =
    rows |> List.mapFold (fun id r -> { r with Id = id }, id + 1) 1

// scan keeps every intermediate (running totals)
let running = xs |> List.scan (+) 0

// unfold generates from state
let powers = Seq.unfold (fun x -> if x > 1000 then None else Some (x, x * 2)) 1
```

`fold` → one result. `mapFold` → a collection *and* a result. `scan` → every intermediate. `unfold` → generate rather than consume. Knowing which of the four fits removes most `let mutable` from F# code.

## When mutation is right

```fsharp
// Local, non-escaping, and measurably better: use it without guilt
let groupAdjacent (xs: 'a[]) =
    let out = ResizeArray()
    let mutable current = ResizeArray()
    for x in xs do
        if current.Count > 0 && x <> current[current.Count - 1] then
            out.Add (current.ToArray())
            current <- ResizeArray()
        current.Add x
    if current.Count > 0 then out.Add (current.ToArray())
    out.ToArray()        // freeze on the way out
```

The test is **escape**: mutable state that never leaves the function is an implementation detail; mutable state in a return value or a field is a design decision you must justify. Freeze (`ToArray`, `Map.ofSeq`, `List.ofSeq`) at the boundary.
