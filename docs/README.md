# Documentation

Start with the page for what you want to do. Everything here is in English; the app
itself speaks German first ([glossary](glossary.md) for the words in between).

## Understand the app

| Page | For |
|---|---|
| [README](../README.md) | What DAOlicious does, screenshots, quick start |
| [How a verdict is made](verdict.md) | The traffic light end to end: flags, people, roles, substitutes, unknown lines |
| [Glossary](glossary.md) | One term per concept: German UI, English UI, code |
| [Product picture and feature map](product/feature-map.md) | Target picture, users, every feature with its status |
| [Principles](product/principles.md) | Product rules every change follows |
| [Rejected ideas](product/rejected.md) | What was dropped on purpose, with the reason |

## Run it

| Page | For |
|---|---|
| [Quick start](../README.md#quick-start) | Demo database and the web app on your machine |
| [Hosting and operations](hosting.md) | Fly.io, secrets, LLM for imports, uploading data |
| [Configuration reference](configuration.md) | Every option and environment variable with its default |
| [Operations runbook](automation/operations.md) | Monitoring, backup, rollback |
| [Security policy](../SECURITY.md) | Reporting a vulnerability |
| [Privacy pack](privacy/README.md) | Legal basis, record of processing, impact assessment (draft before going public) |

## Change it

| Page | For |
|---|---|
| [Contributing](../CONTRIBUTING.md) | Issues, ground rules, checks |
| [Architecture](architecture.md) | Projects, allowed dependencies, where a new feature goes, data stores, access |
| [Data contract](data-contract.md) | `recipes.db` between the Python ingest and the C# runtime, versions |
| [Design system](design/README.md) | Look, tokens, components, News and tours |
| [Knowledge base](knowledge-base/sources.md) | Sources of histamine, lactose, traits and nutrition data ([more intolerances](knowledge-base/more-intolerances.md), [accuracy audits](knowledge-base/accuracy-audits.md)) |
| [Browser extension](../extension/README.md) | The traffic light on recipe portals |
| [Ingest pipeline](../ingest/README.md) | Reading, parsing and rating recipes into `recipes.db`, demo seed, imports |
| [End-to-end tests](../e2e/README.md) | Playwright on phone and desktop: running them, how specs are split |
| [Native app](../src/DAOlicious.App/README.md) | The MAUI Blazor Hybrid app: layout, building it |
| Skills in `.claude/skills/` | Step-by-step recipes for recurring changes: knowledge base, schema, UI checks, verify |

## Why it is the way it is

| Folder | Holds | Rules |
|---|---|---|
| [`adr/`](adr/README.md) | Structural decisions, numbered, never deleted | [when an ADR, when not](adr/README.md#when-an-adr-when-not) |
| [`features/`](features/README.md) | How each live feature works and what it deliberately does not do | written when a feature goes live |
| [`plans/`](plans/README.md) | Designs of features not live yet | deleted once live |
| [`archive/`](archive/README.md) | The original brief and first iteration | cited in code as "BRIEF §n" |

## How the project is built

Most changes are planned, built, reviewed and merged by agents under fixed guardrails:
[automation](automation/README.md), with the playbooks for the [developer](automation/developer.md),
[reviewer](automation/reviewer.md) and [idea](automation/idea-finder.md) agents, the
[backlog](automation/ideas.md) and the [limits](automation/limits.md).
What changed for users: [CHANGELOG](../CHANGELOG.md) and the fragments in
[`changelog.d/`](../changelog.d/README.md).
