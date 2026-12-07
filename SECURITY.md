# Security policy

## Reporting a vulnerability

Please **do not open a public issue** for security problems.

Report them privately through GitHub:
[**Report a vulnerability**](https://github.com/Marvin-Mueller/DAOlicious/security/advisories/new)
(repository tab *Security → Advisories*).

Please include what is affected, how to reproduce it and the impact you expect. You
will get an answer within a few days. Please give us reasonable time to fix the issue
before you disclose it.

## Scope

- The code in this repository: web app and verdict API (`src/`), ingest pipeline
  (`ingest/`), browser extension (`extension/`), CI and deploy workflows (`.github/`).
- The private instance at daolicious.fly.dev runs this code. Do not attack it, do not
  try to guess its password and do not run automated scanners against it. Report
  what you find in the code instead.

## Supported versions

Only the latest state of the `master` branch is supported. There are no maintained
release branches.
