# CLAUDE.md

**Instructions for this repo live in [`AGENTS.md`](AGENTS.md) files, not here.**

Unlike the sister platform, there is no root-level `AGENTS.md` index yet — start at
[`src/AGENTS.md`](src/AGENTS.md), the master instruction file: projects and dependency order,
build and test commands, database and migration rules, service-layer and API conventions, the
SEO URL structure, how this repo applies the platform standard in `C:\code\standards.md` and where it
deliberately deviates from it (and from the sister platform), known gaps.
Every project directory under `src/` has its own `AGENTS.md` with the detail for that layer.

`documentation/` holds two documents with two different audiences:

- `index.html` — a 39-page platform tour written for the president and directors, plus the
  screenshots it uses (`shots/`) and the capture script that produced them (`_capture/`). Read
  `documentation/README.md` before editing it. It is deliberately a **feature** document — what the
  platform does for clinicians and facilities — and carries nothing about the stack, the test
  suites, the deployment target or outstanding engineering work; keep it that way.
- `tech-docs/` — the technical documentation site for developers and architects: architecture,
  every project, the data model, the service layer, the REST API and a generated endpoint
  reference, the web app, the feature subsystems, security, seeding, testing, deployment,
  conventions, and a ranked list of known gaps and documentation drift, with diagrams. It is the
  counterpart of the sister platform's tech-docs and is built the same way: pages are **generated** from
  `tech-docs/_src/parts/` by `_src/build.py`, which also verifies the site. Read
  `documentation/tech-docs/AGENTS.md` before editing it; after a code change, run
  `python build.py --stale` in `tech-docs/_src/` to see which pages describe what you touched.

`deploy.bat` and `deploy-private/` hold the Lightsail deploy pipeline, which shares a server with
the sister platform and another site — see `deploy-private/README-shared-server.md` for the
one-time network/nginx wiring that has to exist before it works. There is no `AGENTS.md` for
this folder; read the batch file and the README directly.

This file is a pointer for tools that look for `CLAUDE.md` first. Do not put instructions in
it — they would drift out of step with the `AGENTS.md` that everything else reads.

After making changes, update the relevant `AGENTS.md` files with anything learned. That rule
lives in `src/AGENTS.md` and applies to all work in this repo. When a change alters architecture,
an endpoint, the data model, a subsystem's rules or the deployment, also update the matching page
in `documentation/tech-docs/` (its `AGENTS.md` has the page-per-change table) and rebuild it.

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

Rules:
- When graphify-out/graph.json exists, run `graphify query "<question>"` before your first grep, search or source-file read for a codebase question, and put this rule in every subagent prompt that explores code. Read raw files only for lines the graph or an earlier read already located. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).
- A committed graphify-out/graph.json is rewritten whole on every build, so a large diff to it in a pull request is expected. Do not flag it as churn or suggest skipping the graph rebuild or its hooks.
