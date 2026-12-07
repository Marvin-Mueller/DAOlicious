# Contributing to DAOlicious

Thanks for your interest! DAOlicious is a small project that started for one household
and is now developed in the open. Issues, ideas and pull requests are welcome.

## Before you start

- **Bugs and ideas:** open an [issue](https://github.com/Marvin-Mueller/DAOlicious/issues/new/choose)
  first. For larger changes, please wait for a reply before you write code, so nobody
  builds something that does not fit the [product picture](docs/product/feature-map.md)
  or was [deliberately rejected](docs/product/rejected.md).
- **Security issues:** never in a public issue, see [SECURITY.md](SECURITY.md).
- **How the project works:** most day-to-day changes are made by AI agents
  ([docs/automation](docs/automation/README.md)). Pull requests from contributors are
  not picked up by that automation; a human reviews them.

## Ground rules

These are not negotiable, the CI and reviews check them:

1. **Ingest is expensive and offline, runtime is cheap and read-only.** Scraping,
   parsing, scoring and any LLM call belong to the ingest pipeline. The web app only
   compares precomputed flags with the profile settings
   ([ADR 0001](docs/adr/0001-ingest-and-runtime.md), [`CLAUDE.md`](CLAUDE.md)).
2. **Load and role are two axes.** How problematic an ingredient is and how much the
   dish depends on it are never mixed into one number.
3. **Every verdict keeps its reasons.** Do not optimize away the per-ingredient
   breakdown the UI uses to answer "why yellow?".
4. **No medical promises** in code, texts or docs.
5. **English everywhere** in the repository: code, comments, docs, commit messages,
   PRs. UI texts live only in `src/DAOlicious.Web/Locales/*.json` (all languages), never
   in code ([ADR 0008](docs/adr/0008-multilingual-ui.md)).
6. **No third-party data:** no recipe texts or images from portals, no real names or
   health data, no copy of the SIGHI list (only the demo excerpt
   `data/sighi-demo.json`, [ADR 0016](docs/adr/0016-public-code-private-data.md)).
7. **Structure** follows [`docs/architecture.md`](docs/architecture.md). Structural
   decisions get an ADR in [`docs/adr/`](docs/adr/README.md).

## Development setup

See the [quick start](README.md#quick-start). In short:

```bash
cd ingest && python3 -m venv .venv && .venv/bin/pip install -e ".[dev]" && cd ..
(cd extension && npm ci)        # only if you work on the extension
scripts/check.sh                # build, tests, linters and guardrails, like CI
```

UI changes: look at them on a phone-sized screen in light and dark mode
([design system](docs/design/README.md)) and add screenshots to the PR.

## Pull requests

- Branch from `master`, one topic per PR, keep it small.
- `scripts/check.sh` passes locally. CI must be green before a merge.
- Add tests for behaviour changes; rating logic stays pure and unit-tested.
- User-visible changes get an entry in [`CHANGELOG.md`](CHANGELOG.md) and the same entry
  in `src/DAOlicious.Web/Locales/changelog/de.md` and `es.md` (CI checks it).
- Fill in the pull request template.

By contributing you agree that your contribution is licensed under the
[GNU AGPL-3.0](LICENSE), like the rest of the code.
