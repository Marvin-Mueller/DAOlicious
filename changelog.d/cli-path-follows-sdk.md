---
kind: technical
---

## en
The ingest, the Docker image and the container start read the .NET target framework from `Directory.Build.props` instead of a hard-coded `net11.0`, so the next .NET major needs no edits there.
