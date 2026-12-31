---
kind: technical
---

## en
Imports and the re-rating after a start load the `anthropic` package only when they ask Claude something. Before, a configured key alone cost about 60 MB per job, on a machine with 512 MB.
