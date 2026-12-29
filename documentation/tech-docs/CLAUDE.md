# CLAUDE.md

**Instructions for this folder live in [`AGENTS.md`](AGENTS.md), not here.**

`documentation/tech-docs/` is the generated technical documentation site (developers and
architects). Edit `_src/parts/<slug>.html` and the hand-authored `assets/`, never the generated
`*.html` pages, then run `_src/run-build.bat` (or `python3 build.py` in `_src/`). Start any update
with `python build.py --stale` and `python build.py --notes`.

This file is a pointer for tools that look for `CLAUDE.md` first. Do not put instructions in it —
they would drift out of step with the `AGENTS.md` next to it.
