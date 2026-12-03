# F# Abstract Syntax Tree (AST) Reference

## Overview

The F# AST represents the parsed structure of F# code before type-checking and code generation. Understanding AST node types aids in writing metaprogramming tools, code generators, linters, and debuggers. The main types are:

- **SynExpr**: Expression nodes (the most common)
- **SynPat**: Pattern nodes
- **SynType**: Type expression nodes
- **SynTypeDefn**: Type definition and module structure
- **SynBinding**: Let-bindings and function definitions

## Expression Nodes (SynExpr)

Expressions are the primary building blocks of F# programs. Key variants:

### Literals and Basic Values
- `SynExpr.Const (const, range)` — Literal constants (integers, strings, booleans, units)
- `SynExpr.Ident (ident)` — Identifier or function name reference
- `SynExpr.LongIdent (isOpt, lid, altNameRef, range)` — Fully qualified names (e.g., `System.IO.File.ReadAllText`)
- `SynExpr.Record (fields, copyExpr, range)` — Record literal or update: `{ x = 1; y = 2 }` or `{ r with y = 3 }`

### Application and Composition
- `SynExpr.App (exprAtomicFlag, isInfix, func, arg, range)` — Function application or infix operator
  - `exprAtomicFlag` indicates if the expression is "atomic" (a single token or parenthesized value)
  - `isInfix` distinguishes prefix operators (e.g., `- x`) from infix (e.g., `x + y`)
- `SynExpr.Paren (expr, lparen, rparen, range)` — Parenthesized expression

### Lambda and Let
- `SynExpr.Lambda (fromMethod, inlineFlag, args, body, parsedData, range)` — Anonymous function: `fun x -> x + 1`
- `SynExpr.LetOrUse (binding, body, range)` — Let or use binding: `let x = 1 in expr`
- `SynExpr.LetOrUseBang (binding, body, range)` — Monadic bind in computation expressions: `let! x = m`

### Pattern Matching
- `SynExpr.Match (seqPoint, expr, clauses, range)` — Match expression
  - `clauses` is a list of `SynMatchClause` (pattern + guard + result)
- `SynExpr.MatchBang (seqPoint, expr, clauses, range)` — Monadic match in computation expressions: `match! expr with ...`

### Type Operations
- `SynExpr.TypeTest (expr, targetType, range)` — Type test: `expr :? SomeType`
- `SynExpr.Upcast (expr, targetType, range)` — Upcast: `expr :> BaseType`
- `SynExpr.Downcast (expr, targetType, range)` — Downcast: `expr :?> ConcreteType`
- `SynExpr.TypeApp (expr, lessRange, tyargs, commaRanges, greaterRange, typeCallInfo, range)` — Explicit type application: `List.empty<int>`

### Collections and Ranges
- `SynExpr.ArrayOrList (isList, elements, range)` — List or array literal: `[1; 2; 3]` or `[|1; 2; 3|]`
- `SynExpr.CompExpr (hasYield, isArrayOrList, expr, range)` — Comprehension or computation expression
- `SynExpr.Range (expr1, op, expr2, expr3, range)` — Range expression: `1 .. 10` or `1 .. 2 .. 10`
- `SynExpr.Tuple (exprs, commas, range)` — Tuple literal: `(1, 2, 3)`

### Computation Expressions
- `SynExpr.ComputationExpr (expr, range)` — Computation expression: `seq { ... }`, `async { ... }`, `task { ... }`

### Conditionals
- `SynExpr.IfThenElse (ifExpr, thenExpr, elseExpr, seqPoint, isFromErrorRecovery, ifToThenRange, range)` — If/then/else

### Member and Object Access
- `SynExpr.DotGet (expr, dotRange, lid, range)` — Member access: `obj.Member` or `obj.Method()`
- `SynExpr.DotSet (expr, lid, argExpr, range)` — Member assignment: `obj.Prop <- value`
- `SynExpr.DotIndexedGet (expr, indexers, dotRange, range)` — Indexed access: `arr.[i]` or `obj.[key]`
- `SynExpr.DotIndexedSet (expr, indexers, argExpr, dotRange, range)` — Indexed assignment: `arr.[i] <- value`

### Special Forms
- `SynExpr.AnonRecd (fields, copyExpr, range)` — Anonymous record: `{| x = 1; y = 2 |}`
- `SynExpr.While (expr, body, range)` — While loop
- `SynExpr.For (ident, expr, expr2, body, range)` — For loop
- `SynExpr.ForEach (ident, expr, body, range)` — For-each loop
- `SynExpr.Do (expr, range)` — Do expression (used for side effects in modules/classes)
- `SynExpr.Assert (expr, range)` — Assertion
- `SynExpr.Null range` — Null literal

### Advanced
- `SynExpr.Lazy (expr, range)` — Lazy value: `lazy expr`
- `SynExpr.Sequential (expr1, expr2, range)` — Sequence of expressions; often implicit in blocks
- `SynExpr.Debugpoint (debugPoint, innerExpr, range)` — Debug point marker (used by debuggers)
- `SynExpr.YieldOrReturn (isReturn, expr, range)` — Yield or return in computation expressions

## Pattern Nodes (SynPat)

Patterns describe how to destructure values in let-bindings, match cases, and function parameters.

### Basic Patterns
- `SynPat.Const (const, range)` — Literal pattern: `1`, `"hello"`, `true`
- `SynPat.Wild range` — Wildcard: `_` (matches anything, binding discarded)
- `SynPat.Ident (ident, altNameRef, accessibility, range)` — Identifier binding: `x`

### Composite Patterns
- `SynPat.Record (fields, range)` — Record pattern: `{ x = px; y = py }`
- `SynPat.Tuple (pats, range)` — Tuple pattern: `(x, y, z)`
- `SynPat.List (pats, range)` — List pattern: `[x; y; z]`
- `SynPat.Array (pats, range)` — Array pattern: `[|x; y; z|]`

### Constructor Patterns
- `SynPat.Named (pat, ident, accessibility, range)` — Named pattern: `pat as name`
- `SynPat.Or (pat1, pat2, range)` — Disjunctive pattern (rarely used in modern F#)
- `SynPat.Ands (pats, range)` — Conjunctive pattern (rarely used)

### Advanced Patterns
- `SynPat.LongIdent (lid, argPats, tyParOpt, range)` — Discriminated union constructor or active pattern: `Some x` or `Even n`
- `SynPat.As (pat, ident, range)` — Binding within a pattern: `(x, y) as p`
- `SynPat.Paren (pat, range)` — Parenthesized pattern
- `SynPat.Attrib (pat, attrs, range)` — Pattern with attributes
- `SynPat.OptionalVal (ident, range)` — Optional parameter pattern (methods only)

## Type Nodes (SynType)

Type expressions describe type signatures and annotations.

### Basic Types
- `SynType.Var (tyvar, range)` — Type variable: `'a`, `'T`
- `SynType.Const (const, range)` — Const type (rarely used; replaced by `SynType.LongIdent` for unit types)
- `SynType.LongIdent (lid, range)` — Named type: `int`, `System.String`, `List`

### Parameterized Types
- `SynType.App (typeExpr, lessRange, typeArgs, commaRanges, greaterRange, isPostfix, range)` — Generic application: `List<int>` or `int list`
- `SynType.Tuple (members, range)` — Tuple type: `int * string * bool`
- `SynType.Fun (argType, retType, range)` — Function type: `int -> string`

### Advanced Types
- `SynType.Array (rank, elemType, range)` — Array type: `int[]` or `int[,]`
- `SynType.Anon range` — Anonymous type (used rarely)
- `SynType.WithGlobalConstraints (ty, constraints, range)` — Type with constraints: `'a when 'a : equality`
- `SynType.Paren (innerType, range)` — Parenthesized type
- `SynType.SignatureParameter (attrs, inlineFlag, optionalFlag, ident, tyOpt, range)` — Parameter in signature

## Type Definition Nodes (SynTypeDefn)

Type definitions describe classes, records, discriminated unions, and type aliases.

### Structure
```fsharp
type TypeName<'a> =
    | Case1 of int
    | Case2 of string * 'a
    with
        member x.Method () = ...
        override x.ToString () = ...
```

Represented as:
- `SynTypeDefn.Type (synComponentInfo, typeRepr, members, range, ...)`
  - `synComponentInfo`: Type name, type parameters, constraints, accessibility
  - `typeRepr`: Union, Record, Class, Alias, or Opaque (see below)
  - `members`: Member definitions (methods, properties)

### Type Representations
- **SynTypeDefnRepr.Union** — Discriminated union: `| Case of Type`
- **SynTypeDefnRepr.Record** — Record type: `{ Field : Type }`
- **SynTypeDefnRepr.ObjectModel** — Class with methods and properties
- **SynTypeDefnRepr.Simple** — Type alias or enum
- **SynTypeDefnRepr.Exception** — Exception definition

## Binding Nodes (SynBinding)

Bindings represent let-declarations and function definitions.

```fsharp
let name = value
let name args = body
let name : Type = value
let rec name = body and name2 = body2
```

Fields:
- `accessibility` — Public, internal, private
- `kind` — Value, Function, Do
- `isInline` — Inline flag
- `isMutable` — Mutable flag
- `attrs` — Applied attributes
- `expr` — The right-hand side expression
- `returnInfo` — Explicit return type, if any

## Matching Pattern and Expression Structure

A match expression contains:

```fsharp
match expr with
| pat1 -> expr1
| pat2 when guard -> expr2
| _ -> expr3
```

Represented as:
- `SynExpr.Match (seqPoint, expr, clauses, range)`
  - `clauses` : list of `SynMatchClause`
    - `SynMatchClause.SynMatchClause (pat, whenExpr, expr, range, ...)`

Each clause is exhaustively checked during type-checking.

## Computation Expression Structure

Computation expressions (async, seq, task, etc.) are lowered to method calls on a builder type.

```fsharp
async {
    let! x = asyncValue
    let y = 42
    return x + y
}
```

Represented internally as method calls on the `AsyncBuilder` type (or similar). The AST retains the syntactic structure, but type-checking translates it.

## Practical Applications

### Code Generation / Metaprogramming
Analyze the AST to generate code, documentation, or domain-specific helpers. Use Roslyn-like APIs or FCS (F# Compiler Services) to parse and walk the tree.

### Linting and Analysis
Walk the AST to enforce style rules, detect patterns, or warn about antipatterns.

### Compiler Extensions
Understand how F# parses, types, and generates code to extend or customize the compiler.

## Resources

- [F# Language Specification](https://fsharp.org/specs/language-spec/) — Formal grammar and semantics
- [F# Compiler Source (Ast.fs)](https://github.com/fsharp/fsharp/blob/main/src/Compiler/Ast.fs) — Authoritative AST definition
- [FCS (F# Compiler Services)](https://fsharp.github.io/fsharp-compiler-guide/) — Programmatic API for parsing and type-checking
