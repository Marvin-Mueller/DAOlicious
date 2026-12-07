---
kind: technical
---

## en
Better logging: the ingest writes its diagnostics through Python `logging` (stdout stays the line protocol the app reads), and failed loads of the recipe list, recipe page and cooking mode go to the app log and the error journal instead of a debug-only trace. The recipe list no longer shows a raw error message.
