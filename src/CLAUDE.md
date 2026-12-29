# CLAUDE.md

**Instructions for this repo live in [`AGENTS.md`](AGENTS.md), not here.**

`src/AGENTS.md` is the master instruction file: projects and dependency order, build and test
commands, database and migration rules, service-layer and API conventions, the SEO URL
structure, testing, known gaps. Every project directory below has its own `AGENTS.md` with the
detail for that layer. The long-form explanation of how the layers fit together, with diagrams, is
the generated site in `../documentation/tech-docs/` (source in its `_src/parts/`).

This file is a pointer for tools that look for `CLAUDE.md` first. Do not put instructions in
it — they would drift out of step with the `AGENTS.md` that everything else reads.

After making changes, update the relevant `AGENTS.md` files with anything learned. That rule
lives in `AGENTS.md` and applies to all work in this repo.
