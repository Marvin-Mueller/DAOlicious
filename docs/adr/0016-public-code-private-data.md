# 0016. Public code, private non-open data

- Status: accepted
- Date: 2026-12-07

## Context
The repo is to become public (visibility, free GitHub Actions minutes).
The histamine rating relies on the SIGHI list. It is not in the public domain and
has no open license, so it must not be published along with it. The same applies to
recipe texts and images from portals and to personal data of the users.

## Decision
- **Full SIGHI list** (`sighi-cache.json`) lives in the private repo
  `Marvin-Mueller/DAOlicious-data`, in the code repo `data/sighi-cache.json` is gitignored.
- **Deploy** fetches it with the secret `DATA_REPO_TOKEN` (fine-grained, only
  this repo) before the build and aborts without the file. The image and thus the live app
  have the full list, the repo does not.
- **Cloud sessions and agents** fetch it in the setup hook when `DAOlicious-data` is connected
  as a project repo.
- **Demo, CI and tests** use only `data/sighi-demo.json`: the 13 ingredients of the
  sample recipes, at most 30 entries (guardrail). Real imports need the full
  list and abort without it instead of silently rating wrongly.
- **Operations**: the hourly check and the filing of feedback run in the code repo since
  2026-12-31 (`watch.yml`, ADR 0009). Its public log names only the kind of a finding; error
  texts and feedback go into issues of the data repo, which stay private. The data repo's
  `ops.yml` is left for runs by hand. The backup runs in the code repo since 2026-12-23 and is
  stored in the data repo (`DATA_REPO_TOKEN` with contents write permission, ADR 0009). The deploy also opens
  `prod-error` issues there (`DATA_REPO_TOKEN` with issues write permission).
- The guardrail forbids `data/sighi-cache.json` in the repo as soon as it is public.
- Screenshots in `docs/` show only demo recipes, tests and docs only made-up names.
- The code is under the **AGPL-3.0** (`LICENSE`, decided 2026-12-07): open to use,
  but whoever builds a service of their own from it discloses their code as well. The
  license does not apply to third-party material, that is listed in `THIRD_PARTY_NOTICES.md`.

## Consequences
- Two repos instead of one; whoever changes the list works in the data repo.
- A fork without access to the list runs with demo data, but cannot rate real recipes.
  That is intended.
- The old history contains the list. That is why the public repo starts fresh from
  a cleaned state (`scripts/publish-snapshot.sh`), the old one stays private as an archive.

## Rejected alternatives
- Rewriting the history in the same repo: old commits stay retrievable on GitHub via
  closed PRs.
- List encrypted in the public repo: needlessly complicated, and the key
  would still have to be distributed privately.
