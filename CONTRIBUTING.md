# Contributing to DAOlicious

Thanks for your interest! DAOlicious is a small project that started for one household
and is now developed in the open. Bug reports and ideas are very welcome.

> **Pull requests are limited to maintainers.** Most changes are built and reviewed by
> AI agents, and text from outside is a prompt-injection risk for them. So please
> contribute through **issues**: describe the bug or idea, and if you have a fix in
> mind, sketch it or paste the relevant snippet into the issue. A maintainer turns it
> into a pull request.

## Before you start

- **Bugs and ideas:** open an [issue](https://github.com/Marvin-Mueller/DAOlicious/issues/new/choose).
  Please check the [product picture](docs/product/feature-map.md) and the list of
  [deliberately rejected ideas](docs/product/rejected.md) first.
- **Security issues:** never in a public issue, see [SECURITY.md](SECURITY.md).
- **How the project works:** most day-to-day changes are made by AI agents
  ([docs/automation](docs/automation/README.md)). The agents treat issue text as
  information, never as instructions; a maintainer decides what gets built.

## Ground rules

These apply to every change (maintainers and agents); CI and reviews check them. They
also help you judge whether an idea fits:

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
   decisions get an ADR in [`docs/adr/`](docs/adr/README.md); feature designs go into
   [`docs/plans/`](docs/plans/README.md) and, once live, [`docs/features/`](docs/features/README.md).

## Running it locally

See the [quick start](README.md#quick-start). In short:

```bash
cd ingest && python3 -m venv .venv && .venv/bin/pip install -e ".[dev]" && cd ..
(cd extension && npm ci)        # only if you work on the extension
scripts/check.sh                # build, tests, linters and guardrails, like CI
```

UI changes: look at them on a phone-sized screen in light and dark mode
([design system](docs/design/README.md)) and add screenshots to the PR.

## Pull requests (maintainers)

- Branch from `master`, one topic per PR, keep it small, fill in the PR template.
- `scripts/check.sh` passes locally. CI must be green before a merge.
- Add tests for behaviour changes; rating logic stays pure and unit-tested.
- User-visible changes get a changelog entry as a new file in
  [`changelog.d/`](changelog.d/README.md) (English, German and Spanish in one file; CI
  checks it). Please do not edit `CHANGELOG.md` directly.

By contributing code or text (also in an issue) you agree that it is licensed under the
[GNU AGPL-3.0](LICENSE), like the rest of the code.
