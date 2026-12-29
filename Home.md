---
tags: [vault-index]
---

# LocumTenens — Vault Home

Entry point for browsing this repo's documentation in Obsidian. The actual instructions for
working in the repo live in the `AGENTS.md` files, starting at [[src/AGENTS|src/AGENTS.md]] —
see [[CLAUDE|CLAUDE.md]] for why.

## Start here

- [[CLAUDE|CLAUDE.md]] — pointer explaining the `AGENTS.md`-based doc structure
- [[src/AGENTS|src/AGENTS.md]] — master instructions: build/test commands, project order, DB & migration rules, API conventions, SEO URL structure
- [[documentation/README|documentation/README.md]] — read before touching the platform-tour doc
- [[documentation/tech-docs/AGENTS|documentation/tech-docs/AGENTS.md]] — the technical documentation site (open `documentation/tech-docs/index.html` in a browser); read before editing it
- [[deploy-private/README-shared-server|deploy-private/README-shared-server.md]] — Lightsail deploy / shared-server wiring

## Per-project AGENTS.md

- [[src/Nullref.LocumTenens.Domain.Types/AGENTS|Domain.Types]]
- [[src/Nullref.LocumTenens.DataStorage/AGENTS|DataStorage]]
- [[src/Nullref.LocumTenens.DataStorage.Migrations/AGENTS|DataStorage.Migrations]]
- [[src/Nullref.LocumTenens.DataStorage.Services.Core/AGENTS|DataStorage.Services.Core]]
- [[src/Nullref.LocumTenens.DataStorage.Services.Core.Tests/AGENTS|DataStorage.Services.Core.Tests]]
- [[src/Nullref.LocumTenens.Infrastructure/AGENTS|Infrastructure]]
- [[src/Nullref.LocumTenens.MockData/AGENTS|MockData]]
- [[src/Nullref.LocumTenens.MockData.TestHarness/AGENTS|MockData.TestHarness]]
- [[src/Nullref.LocumTenens.WebsiteApi/AGENTS|WebsiteApi]]
- [[src/Nullref.LocumTenens.WebsiteApi.Tests/AGENTS|WebsiteApi.Tests]]
- [[src/Nullref.LocumTenens.WebsiteApi.ValidatorTests/AGENTS|WebsiteApi.ValidatorTests]]
- [[src/Nullref.LocumTenens.Website/AGENTS|Website]]

## E2E docs

- [[src/Nullref.LocumTenens.Website/e2e/README|Website/e2e/README.md]]
- [[src/Nullref.LocumTenens.Website/e2e/scripts/README|Website/e2e/scripts/README.md]]

## Claude Project handover notes

Mirrored from the `LocumTenens` claude.ai project (`claude/*.md` docs there); see
[[Claude Project Notes/index|Claude Project Notes]].

## Notes

- Non-doc build output (`bin/`, `obj/`, `node_modules/`, `deploy-out/`, `packages/`, `.vs/`) is
  excluded from Obsidian's file explorer/search via `.obsidian/app.json`, but still tracked/ignored
  by git exactly as before — the vault config doesn't change what git does.
- `.obsidian/workspace.json` is git-ignored (personal, per-machine window layout); the rest of
  `.obsidian/` (plugin lists, exclusions) is committed so the vault opens the same way for anyone
  who clones the repo.
