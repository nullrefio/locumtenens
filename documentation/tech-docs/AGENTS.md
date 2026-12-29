# AGENTS.md — documentation/tech-docs

## What this is

`documentation/tech-docs/` is the technical documentation site for the LocumTenens platform,
written for **software developers and architects**. It is the long-form companion to the
`AGENTS.md` files under `src/`: those are working notes for whoever changes the code next; this is
the explanation of how the layers and applications fit together, with diagrams.

It is a **build output plus its source**. Nothing here is compiled into the product, referenced by
the solution, or shipped by `deploy.bat`.

It is deliberately separate from `documentation/index.html` (the platform tour for the president
and directors, described in `documentation/README.md`). That document is a feature document and
must stay free of stack, test and deployment detail; this one is where that detail lives.

```
documentation/tech-docs/
  AGENTS.md                    This file. Read it before editing anything here.
  CLAUDE.md                    Pointer to this file.
  index.html … maintaining.html   GENERATED — 18 pages. Never edit these.
  assets/
    styles.css                 Hand-authored. Edit in place.
    docs.js                    Hand-authored. Edit in place.
    diagrams/*.svg             Hand-authored diagrams. Edit in place.
  _src/
    build.py                   Page shell, navigation, per-page sources, verifier, --stale, --notes
    run-build.bat              Windows wrapper around build.py
    parts/<slug>.html          EDIT HERE — one body fragment per page
    tools/endpoints.py         Regenerates the endpoint catalog on api-reference from the controllers
```

Screenshots are **not copied** into this folder. Pages reference the platform-tour captures in
`documentation/shots/` as `../shots/<name>.png`, so the two documents share one set of images and
a re-capture (`documentation/_capture/`) refreshes both. The verifier fails if a referenced shot
is missing. If this folder is ever published on its own, copy the shots it uses alongside it.

## The one rule

**`_src/parts/*.html` is the source. The 18 `*.html` files in `tech-docs/` are generated.**
Each generated page says so in an HTML comment at the top and in its footer. If you find yourself
editing `tech-docs/api.html`, stop and open `_src/parts/api.html`.

The shared shell (top bar, sidebar, footer, `<head>`, the "Sources for this page" panel, prev/next)
lives once in `SHELL` / `build_nav` / `build_sources` in `build.py`.

## Building

```
cd documentation\tech-docs\_src
run-build.bat              REM rebuild all pages, then verify everything
run-build.bat --check      REM verify only, write nothing
python build.py --stale    REM which pages' source files changed since BASELINE?
python build.py --notes    REM list every <!-- MAINT: --> note left in the parts
```

Python 3 on `PATH`, nothing else — no packages, no npm. `python3 build.py` from `_src/` works the
same on Linux/macOS. **The build exits non-zero on any problem**, so it can go in a pre-commit hook
or a CI job (there is no CI in this repo today).

## How to update the docs after a code change (the workflow)

1. `python build.py --stale`. Every page lists the repo paths it describes (`sources` in `PAGES`);
   this diffs them against `BASELINE` (the commit the content was last verified against) plus
   uncommitted changes, and names the pages to re-read and the files that moved under them.
2. `python build.py --notes` lists the `<!-- MAINT: … -->` comments in the parts. They record where
   a figure came from, how to re-derive it, and what is expected to change next. Read the ones on
   the pages you are touching.
3. Edit the parts (and SVGs) — **derive every number from the code**, never from another document.
   The recipes are in the MAINT notes and in "Re-deriving the headline figures" below. If any
   controller changed, run `python tools/endpoints.py --write` to regenerate `api-reference`
   (only the block between its BEGIN/END GENERATED markers is replaced).
4. Update `backlog.html` if you fixed or found a gap. Resolved items are marked (`b-fixed`), not
   deleted — the reasoning outlives the defect.
5. Bump `VERSION` / `BUILT` in `build.py`, move `BASELINE` to the commit you verified against,
   rebuild, and fix anything the verifier reports.
6. Add a dated entry to the change log at the bottom of this file: which pages changed and why.

## Which page to update after a code change

| Change | Page(s) |
|---|---|
| New project, layer, package or dependency direction | `architecture`, `applications` (+ `layers.svg`, `project-graph.svg`, `system-context.svg`) |
| Entity, configuration, enum, migration | `data-layer` (+ `erd-*.svg`) |
| Service, business rule, feature slice, CQRS attribute | `service-layer`; the subsystem page if it is jobs/search, hiring, messaging, resume/credentials |
| Endpoint, model, status code, `openapi.json` | run `python tools/endpoints.py --write` (regenerates `api-reference`), then `api` (rules + access counts), `web-app` if the client changed |
| URL shape, slugs, resolvers, search filters, geocoding, `calc_distance` | `seo-search` (+ `seo-routing.svg`, `geocoding.svg`) |
| Applications, interviews, offers, job status, templates, seats, analytics, messaging, notifications | `hiring-workflow` (+ its SVGs) |
| Resume upload/parse, credentials, profile completeness, public profile | `clinician-profile` (+ `resume-parse.svg`) |
| Auth, hashing, tokens, roles, seat roles, rate limiting, CORS | `security` (+ `auth-sequence.svg`) |
| React app: routes, `src/lib`, design system, tooling | `web-app` (+ `web-app-structure.svg`) |
| Seeder / TestHarness | `data-seeding` (+ `seed-shape.svg`) |
| Tests (any suite), smoke, e2e | `testing` (+ `test-topology.svg`) |
| `deploy-private/` (untracked) | `deployment` (+ `deployment.svg`) |
| A convention or a deliberate deviation from `standards.md` | `conventions` |
| Any gap fixed or found; any AGENTS.md drift | `backlog` (and its stat strip) |

Headline figures appear in more than one place. When one moves, grep the parts **and the SVGs**
for it: `index` (stat strip), `architecture` (layer table), `applications`, `api`, `testing`, and
the labels baked into `system-context.svg`, `layers.svg`, `project-graph.svg`, `test-topology.svg`.

## Re-deriving the headline figures

Run from `src/`. These are the commands the current figures came from.

| Figure | Current | How |
|---|---|---|
| .NET projects in the solution | 11 | count `<Project` in `LocumTenens.slnx` |
| Controllers / endpoints | 16 / 122 | `python tools/endpoints.py` (from `_src/`) prints both, per controller |
| CQRS methods | 121 (55 query, 66 command) | count `[QueryMethod` / `[CommandMethod` in Services.Core |
| Feature slices | 18 | `ls Services.Core/Features` |
| Tables / indexes | 43 / 213 | count `CreateTable` / `CreateIndex(` in the `InitialCreate` migration |
| Entity classes | 43 + 1 abstract base | `ls DataStorage/Entity` (the base is `ClinicianParsedItemBase`) |
| Enums | 13 | `ls Domain.Types/*Constants.cs` |
| Services.Core.Tests | 170 pass, 1 skip | `[Fact]` + `[InlineData]` rows; confirm with `dotnet test` |
| WebsiteApi.Tests | 110 | `dotnet test` (includes a `[MemberData]` theory over every registered service) |
| ValidatorTests | 35 | `[Fact]` count |
| e2e spec files / `test()` calls | 19 / 88 | `ls e2e/tests`; grep `test(` |
| `index.css` lines | 2,513 | `wc -l` |

Assume a draft's counts are wrong until re-derived; the sister platform docs found eleven wrong
numbers in their first review pass.

## What the verifier checks, and why

Same checks as the sister platform builder (each one corresponds to a mistake that has been made
before), plus three:

| Check | Why |
|---|---|
| Named entities in SVG | `&mdash;` `&rarr;` `&nbsp;` are invalid in SVG and blank the whole diagram. Use the literal character or `&#8212;`. |
| SVG class vs presentation attribute | A `<style>` rule overrides a presentation attribute on the same element (invisible text). Use inline `style=`. |
| SVG well-formed; has `role="img"`, `<title>`, `<desc>` | Diagrams carry real information; `<desc>` is the screen-reader version. |
| Tag balance, duplicate `id`s | A stray close tag once swallowed a heading; duplicate ids break the TOC. |
| Exactly one `<h1>` per page | Same rule as the product's own pages. |
| Internal links and `#anchors`, `<img>` targets and `alt` | Anchors rot when a section is renamed; screenshots live outside this folder. |
| Every SVG in `assets/diagrams/` is referenced by some page | An orphaned diagram is usually one a page stopped showing by mistake. |
| `PAGES` ↔ `NAV_GROUPS` agree | A page missing from the sidebar is unreachable. |
| CRLF on every text file | Root `.gitattributes` (standards §2). Most tools write LF; this is invisible in a diff. |

## Page-body conventions

Fragments are body content only. Each opens with a maintenance comment, then the header:

```html
<!-- MAINT: Sources are listed in build.py PAGES. <what this page owns, where its numbers come from> -->
<span class="eyebrow">Section 05 · REST API</span>
<h1>REST API</h1>
<p class="lede">One sentence framing what this section covers.</p>
```

The `lede` becomes the page's `<meta name="description">`.

| Pattern | Markup |
|---|---|
| Section / subsection | `<h2 id="…">` / `<h3 id="…">` — always an `id`; the TOC and permalinks are built from them |
| Table | `<div class="table-wrap"><table>…</table></div>`; `class="tight"` for dense reference tables |
| Callout | `<div class="note">` / `tip` / `warn` / `danger` + `<span class="note-title">…</span>` |
| **Maintainer note (visible)** | `<div class="maint"><span class="maint-title">Maintainer note</span>…</div>` — for things a reader should also know are provisional |
| **Maintainer note (hidden)** | `<!-- MAINT: … -->` — for the next editor only; listed by `--notes` |
| Diagram | `<figure><img src="assets/diagrams/x.svg" alt="…"><figcaption><b>Figure N.M — Title.</b> …</figcaption></figure>` |
| Screenshot | `<figure class="shot"><img src="../shots/x.png" alt="…" loading="lazy">…</figure>`; side by side in `<div class="shots">` |
| Code block | `<div class="code-label">path</div><pre><code>…</code></pre>` — escape `<`, `>`, `&`; manual highlight spans `c k s t n hl` |
| Definition list | `<dl class="defs">` |
| Card grid / stat strip | `<div class="cards"><a class="card">…` / `<div class="stats"><div class="stat"><div class="v">…</div><div class="l">…</div></div>` |
| HTTP verb / auth chips | `badge b-get b-post b-put b-delete`, `b-anon b-auth b-clin b-fac`; status `b-fixed b-open b-risk` |

Figure numbers are `Figure <section>.<n>`, e.g. the second figure on page 07 is `Figure 7.2`.

## Diagram conventions

Hand-authored SVG. No Mermaid, no Graphviz, no build step: they are committed source and
reviewable in a diff.

- **Palette = the product's** (`src/Nullref.LocumTenens.Website/src/index.css`): journey `#0077c8`
  (primary strokes/arrows) with tints `#e5f1fa` `#bfddf1` `#7fbae3`; midnight `#172236` / `#2a3953`
  (titles); muted text `#5f6a7e`; code-ish text `#00619f`; emerald `#009639` / `#e5f4eb`; sunflower
  `#fab300` / `#fef7e5` (ink `#7a5700`); pomegranate `#8a1b61` / `#f3e7ef`; pepper `#ea3219` /
  `#fdeae7` (ink `#b0240f`); teal `#1a5051` / `#e8edee` (data stores); neutral lines `#cfd8e3`,
  panels `#f6f8fa`. Gray dashed boxes = not in this repo / not implemented.
- `viewBox="0 0 960 H"` with matching `width`/`height`, a white background `<rect>`. Pages scale
  to 100%, so keep text ≥ 9.5px.
- `role="img"`, `<title id>` and `<desc id>` referenced by `aria-labeledby`. Write `<desc>` as prose.
- One `<style>` inside `<defs>`; per-element overrides via `style="…"`, never a presentation
  attribute on a classed element.
- Arrowheads are `<marker>`s with a **per-file id prefix** (`sc-a`, `ly-a`, …) so two diagrams on
  one page cannot collide.
- Font: `font-family="Inter, 'Segoe UI', sans-serif"` on the root; monospace labels use
  `'JetBrains Mono', Consolas, monospace`.
- Route connectors through empty corridors; never across a box or a label.
- Diagrams render on a white "paper" panel even in dark mode, so draw for a white background.

## Accuracy discipline

- **Code is authoritative.** Where an `AGENTS.md` (or this site) and the code disagree, the code
  wins; fix the document and record the drift in `backlog.html#doc-drift`.
- **Verify counts, do not copy them** (see "Re-deriving the headline figures").
- **Prefer claims that cannot rot**: "reference ids are 8 random `[A-Z0-9]` characters" rather
  than a specific id.
- **`backlog.html` holds findings, not speculation.** Confirm against code before adding.

## Constraints

- No browser storage in `docs.js`. Progressive enhancement only — every page reads correctly with
  scripting off.
- Offline-tolerant: the only external request is Google Fonts, with system-font fallbacks.
- Relative paths only, so the folder works from `file://`, any web server subdirectory, or a wiki.
- CRLF everywhere, including `_src/`. The verifier enforces it.
- Dark mode follows `prefers-color-scheme` by re-pointing tokens in `styles.css`; never give a color
  its only definition in the dark block.

## Change log

### 1.0 — 26 September 2026 (baseline `a2605038`)

First version: 18 pages (one of them, `api-reference`, generated by `tools/endpoints.py`), 18 diagrams, written by reading the source rather than transcribing the
`AGENTS.md` files. Structure, builder and verifier follow the sister platform tech-docs so both
sites are maintained the same way; this builder adds per-page `sources`, `--stale` and `--notes`.
Reading the code turned up ten places where repo documentation had drifted from the code; they are
listed in `backlog.html#doc-drift` and the affected `AGENTS.md` files were corrected in the same
change.
