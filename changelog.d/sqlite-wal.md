---
kind: technical
---

## en
The recipe database now uses SQLite's write-ahead log: the app keeps reading while an import or the re-rating after a deploy writes, instead of waiting for it.
