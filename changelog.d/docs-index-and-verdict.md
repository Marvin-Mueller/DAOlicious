---
kind: technical
---

## en
Documentation: a docs index (`docs/README.md`), one page on how a verdict is made, a glossary of UI and code terms, an index of the feature documents, and up-to-date ADR and plan statuses. A new test checks every relative Markdown link, every `docs/…md` path cited in the code and the ADR index, also on docs-only PRs. The ingest CLI loads a custom SIGHI cache through the knowledge base instead of a copy of its loader.
