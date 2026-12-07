# Split the import module

- Status: implemented (automated)
- Date: 2026-12-07
- Origin: backlog entry `split-import` in `docs/automation/ideas.md`

## Problem and benefit

`ingest/daolicious_ingest/import_recipes.py` had 878 lines (limit 450, a legacy cap of 900 in
the guardrails): image download, URL import, refresh of all stored recipes and the command line
in one file. Every change to one of them meant reading all of it, and it kept parallel PRs
colliding in the same file.

## Alternatives considered

- **Leave it under the legacy cap**: the next feature in the import would hit 900 lines.
- **Package `import/` with submodules**: more churn in imports for no extra benefit; flat
  modules match the rest of `daolicious_ingest`.

## Design

Pure move, no behaviour change:

| Module | Contents |
|---|---|
| `recipe_images.py` | image download (safe fetch, size cap, extension) |
| `importer.py` | `ImportResult`, `_build_recipe_dict`, `import_url`, `import_many`, `error_code` |
| `refresh.py` | `is_refreshable_url`, `read_source_urls`, `refresh_all`, re-rating stored drafts |
| `import_recipes.py` | the command line; re-exports the public names via `__all__` |

The web app keeps calling `python -m daolicious_ingest.import_recipes`; callers inside the
ingest (`pipeline`, `rerate`, `import_draft`) import from the new modules directly.

## Architecture

Ingest only (ADR 0002); runtime untouched. No contract change: same DB writes, same CLI.

## Test strategy

The existing suite (569 tests) runs unchanged except import paths: `test_llm_role` takes
`_build_recipe_dict` from `importer`, the image-fetch tests patch `recipe_images`. The CLI tests
still patch `import_recipes.refresh_all`, which proves the re-export path the web app uses.

## Risks

Code that patched private names on `import_recipes` (only tests did) must patch the new module.

## Acceptance criteria

- No ingest file above 450 lines from this module; `scripts/check.sh python` green.

## Out of scope

- Removing the `legacy_cap` entry for `import_recipes.py` in `scripts/guardrails.sh` (protected
  path, manual).
