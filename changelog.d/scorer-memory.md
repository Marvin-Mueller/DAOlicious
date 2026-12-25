---
kind: technical
---

## en
Rating a recipe on the server needs less than half the memory (27 instead of 67 MB): the scorer is shipped precompiled and no longer uses a regex engine that alone took 10 MB.
