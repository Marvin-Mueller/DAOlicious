# Plan: complete daily backup from one list of data files

- Status: in progress
- Date: 2026-12-07
- Origin: automatic (backlog entry `backup-complete`)

## Problem and benefit

The backup bundle (`/ops/backup`, `BackupArchive`) and `deploy/restore-data.sh` each keep
their own hand-written list of the JSON files next to the profiles. `shopping-share.json`
(the shared Bring! link) is missing from both, so after a restore the link people already
use stops working. Every new file store has to be remembered in two places; when it is
forgotten, its data silently drops out of the backup.

(Details follow.)
