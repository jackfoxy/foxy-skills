---
name: urbit-port-paradigm
description: Architecture paradigm for converting a foreign (non-Urbit) app into an Urbit Hoon Gall app, or building any Gall app with a browser UI. Thin client — logic runs on the ship in Hoon, JS and CSS are minimal glue, markup is Sail, UI infrastructure is urui. Development projects carry no versioning. Use when planning, porting, reviewing, or extending such an app, or when deciding whether code belongs in the agent or the browser.
user-invocable: true
disable-model-invocation: false
---

# Urbit port paradigm

How a foreign app becomes a Gall app. Apply to plans, code, and reviews.

## 1. Thin client: logic on the ship

- Logic belongs in the Gall agents, in Hoon. The ship is the server.
- Where JS logic can become Hoon logic, convert it and prefer the Hoon.
- Data leaves the ship finished: merged, themed, validated, filtered, capped.
  The browser renders it unchanged.
- Results the UI should ignore (stale, superseded) are dropped by the agent, not the browser.
- Errors arrive ready to display (for an editor: row, column, text).
- Listings, file trees, defaults, and save checks are agent responses, not browser state.
- Downloads that need no browser rendering (JSON, standalone HTML, CSV) are built on the ship
  and served from a GET route with `Content-Disposition`.

## 2. The browser does only what needs a browser

Rendering with a third-party library, editor wiring, sending requests, timers, and exports
that need the rendered page (e.g. PNG/SVG from a canvas). Nothing else: no data shaping,
building, merging, validation, or state beyond what is open on screen.

## 3. Markup, JS, CSS in Hoon

- Markup is Sail (`manx`). No HTML templates in cords.
- Remaining authored JS and CSS are cords in `lib/` arms (pattern: `lib/urui-js.hoon`).
- Values reach JS as Hoon-encoded JSON (`en:json:html`), never by string-building JS from raw text.
- `/web` holds only unmodified third-party bundles, loaded with `/*`. Never patch them;
  behaviour changes go in a `lib/` arm that runs after them.
- A new `/web` file needs a stated reason: third-party, binary, or too large for a cord.

## 4. UI infrastructure: urui

Browser UI is built on urui, not hand-rolled. Source: `~/gitrepos/urui` (source only, no `%urui` desk).

- urui provides the three-pane workbench: explorer, Clay-backed document stores and tabs, Ace host,
  previews, resizable panes, dialogs, menus, theming, keyboard, session record.
- The consumer copies urui's `sur/urui.hoon`, `lib/urui-*.hoon`, `web/ace/` and test suites into its desk
  with `bin/sync.sh`; `.urui-sync.json` records the revision.
- **Never edit synced urui copies.** Change urui upstream, then sync.
- The consumer owns only its domain: `$app-config`, `$shell-spec`, panes, rendering, commands, results.
- urui's JS runtime is shared infrastructure; the thin-client rule governs the consumer's own `app-js`.
- Contract reference: the `urui-protocol` skill (foxy-skills; references: contracts, architecture,
  extension-workflows, validation). Load it before touching any urui boundary.
  Repo-relative paths in it (`bin/`, `tests/`) mean the urui checkout.
- Page regressions (Sail DOM/CSS/JS broken on one branch, fine on another):
  the `sail-branch-regression-debugger` skill. Written for graph-viz; the method carries over.
- Complete consumers to copy from: graph-viz `lib/gviz-web.hoon`, obelisk `lib/obelisk-web.hoon`;
  smallest: urui `tests/fixture/lib/urui-fixture-docs.hoon`.

## 5. Development projects: no versioning

- No state version tags (`state-0`, `versioned-state`, `%0`), no migrations, no upgrade paths,
  no compatibility shims, no release numbers.
- `on-load` keeps old state when it still fits the mold, otherwise starts empty.
- Breaking changes are made in place; reinstall when needed.
- Required format fields (docket `version`) stay fixed and untracked.
- Not versioning: dependency pins (e.g. a vendored library version) and urui's own
  session-record version inside `$app-config`.

## 6. Porting checklist

1. Inventory where the foreign app's logic runs: server, client, build step.
2. Assign each piece: Gall agent (default), `lib/` Hoon, or browser (only per section 2).
3. Map the UI onto urui panes, bands, and document stores before writing any page code.
4. Vendor third-party bundles unmodified in `/web`; everything authored goes in `lib/`.
5. Every unit ends in a working desk. At review, ask: could any JS here be a Hoon arm? If yes, move it.
6. Follow `hoon-style-guide` for all Hoon.

## Worked example

`%plot` (Plotly.NET-style charting): `~/FoxyLabs/plot/plan.md`, sections 1 (decisions 11–12) and 4.5.
