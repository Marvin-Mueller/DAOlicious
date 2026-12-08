---
kind: technical
---

## en
The recipe DB carries a schema version (`PRAGMA user_version`), and one contract file (`data/recipes-db-contract.json`) is tested by both the ingest and the app; `/ops/status` shows the version of the DB and of the app (ADR 0026).
