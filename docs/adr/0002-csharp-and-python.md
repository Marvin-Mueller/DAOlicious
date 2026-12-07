# 0002. C# for domain and runtime, Python for scraping

- Status: accepted
- Date: 2026-06-11 (recorded afterwards 2026-12-07)

## Context
The domain should be type-safe, pure and easy to test. For reading recipe
portals, `recipe-scrapers` (Python) is the most mature tool.

## Decision
Domain, knowledge base and runtime in C#/.NET. Scraping and parsing in Python.
Rating stays exclusively in C# (`RecipeScorer`); Python calls it via
`DAOlicious.Ingest.Cli` (JSON in, JSON out). The boundary to the runtime is the
SQLite DB.

## Consequences
- Two toolchains in CI and container.
- Process chain web → Python → .NET CLI on import; paths must match
  (known weak spot, see candidates in `docs/automation/ideas.md`).
- The data contract must be changed on both sides together (skill `change-schema`).

## Rejected alternatives
- Everything in C#: no equivalent recipe scraper.
- Everything in Python: domain and web app less strictly typed, no Blazor.
