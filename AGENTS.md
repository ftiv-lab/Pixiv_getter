# AGENTS.md — Pixiv_getter Bootstrap

This repository now uses a `docs/public` + `docs/internal` split.

## Startup Reads

When working in the local development workspace, read these in order:

1. `AGENTS.md` (this bootstrap file)
2. `docs/internal/AGENTS.md` if it exists
3. `docs/internal/Claude_Code_Plan/MVP開発計画_Pixiv_getter.md` if it exists
4. `docs/internal/CODEX_Plan/CODEX_専門家レビュー.md` if it exists

## Important Notes

- `docs/internal/` is for local internal planning, handoff, and review material
- `docs/public/` is for public-facing documentation
- `data/config.json`, `downloads/`, `dist/`, and `artifacts/` are local-only runtime outputs
- A public GitHub clone may not contain `docs/internal/`

## Public Source of Truth

Use these as the public-facing entry points:

- `README.md`
- `docs/public/`
- `src/`
- `gui/`
- `tests/`
- `tools/`

## Internal Source of Truth

If present locally, use these for planning and implementation context:

- `docs/internal/AGENTS.md`
- `docs/internal/Claude_Code_Plan/`
- `docs/internal/CODEX_Plan/`
