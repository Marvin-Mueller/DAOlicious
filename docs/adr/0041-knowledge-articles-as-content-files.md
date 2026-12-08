# 0041. Knowledge articles: content files, linked from the stored reasons

- Status: accepted
- Date: 2026-12-08 (trimmed to the structural decision on 2026-12-08)

How the feature works (layout, pages, what an article may say):
[features/knowledge-articles.md](../features/knowledge-articles.md).

## Context
People need short, sourced explanations behind the one-line "why" of a verdict. That prose
has to live somewhere, be translated, and be found from a reason without a knowledge base
lookup at runtime (ADR 0001).

## Decision
- Articles are **content files embedded in the web project**
  (`src/DAOlicious.Web/Articles/<id>.md`, one section per language, shared
  `Articles/sources.json`), like the changelog fragments (ADR 0023). They are not UI locale
  keys (ADR 0008 keeps keys for UI strings) and not knowledge base data.
- A reason finds its articles through **fixed topic keys of the stored flag axes**
  (`ArticleTopics.For(flag, concerns)`), never through ingredient names: the runtime maps a
  handful of enum values to file ids, with no knowledge base and no network.
- Articles are written and reviewed in the PR; nothing is generated at runtime or at ingest.

## Consequences
- `docs/architecture.md` lists `Articles/` as the place for explanations for people.
- Articles stay valid without re-rating, because they hang on the axes of the flags.
- CI checks every file (languages, topics, sources, length).

## Rejected alternatives
- **Prose in `Locales/*.json`:** hard to review and translate, and the locale rules do not
  fit optional prose.
- **One article per ingredient:** needs a lookup at runtime or a stored field per line, and
  comes too close to republishing the SIGHI list (ADR 0016).
- **Generated articles:** unreviewed health text.
