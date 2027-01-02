# Limits, usage budget and run ledger

Read by every run before its first `fire_trigger` or budget decision. The values here
are the single source; `scripts/run-budget.sh` and `scripts/auto-triage.py` read the table.

## Throughput limits

The single source for how hard the automation pushes; developer.md and reviewer.md refer
to these values. The reason for limits is review capacity, merge conflicts and Claude
usage, not the technology; the maintainer can change the numbers here.

**Boost until 2027-01-04 00:00 UTC**. Compare
the current UTC time with this date at the start of every run: before that moment the
"Boost" column applies, afterwards the "Normal" column, without anyone having to change
anything. To end the boost early, set the date to the past.

| Value | Normal | Boost |
|---|---|---|
| Max open auto PRs (drafts included; `auto/ideas-…` and Dependabot do not count) | 10 | 20 |
| Max developer runs in parallel (open auto PRs with `auto:in-progress`, without those a reviewer holds: `auto:review-requested`) | 6 | 12 |
| Max review runs in parallel (active `auto-review-active` heartbeats) | 2 | 5 |
| Fan-out only while at least this many more free entries remain | 2 | 1 |
| Max fan-out per run (developer runs fired right after reserving an entry) | 1 | 3 |
| Fire the idea agent when free "Core track" and "Ready" entries drop below | 3 | 24 (2 × parallel) |
| Max fired runs per rolling 60 minutes (all kinds, ledger below) | 5 | 30 |
| Max fired runs per rolling 24 hours (all kinds, ledger below) | 100 | 300 |
| Weekly Claude usage kept free for the maintainer (%, "Weekly usage budget" below) | 10 | 10 |

**Reserve exception from 2026-12-24 07:55 until 2026-12-24 12:00 UTC: 2** (percent). Until then this value replaces
the reserve row, see "Reserve exception" below.

**Conflict brake (always):** if **4 or more** open auto PRs currently have a merge
conflict (`mergeable: false` on `GET .../pulls/<n>`), no fan-out and no successor runs;
the runs work off the conflicts (developer.md section 2) until fewer remain.


## Weekly usage budget

The maintainer's Claude plan has a weekly usage limit; when it is used up, every run and every one
of the maintainer's own threads stops until it resets. The automation runs at full speed (the throughput
table) until usage reaches 100 % minus the reserve in the throughput table, then stops new
work until the reset. It does **not** spread usage evenly over the week: the same work gets
done either way, only sooner (decided 2026-12-09). The reserve keeps room for manual work.

- **Reading the meter:** every session sees the account's weekly usage in its own transcript.
  At the start of a run, call `get_session` without an id (your session id), then
  `list_events` for that id with `kinds: ["rate_limit_event"]` and `limit: 100`, and take
  the newest event's `rate_limit_info.unifiedWindows.seven_day.utilization` (0..1) and
  `resetsAt` (epoch seconds). The number includes manual threads and other projects on the account,
  so the budget automatically leaves room for them.
- **Checking it:** pass both to the budget script once per run, before any decision about
  new work or firing: `scripts/run-budget.sh <dev|review|idea> --usage <utilization>
  --resets-at <resetsAt>`. Later checks in the same run pass the same values again. If no
  `rate_limit_event` is there, call the script without them; it then uses the newest
  reading in the ledger (up to 3 hours old).
- **What it computes:** the script records the reading in the run ledger as
  `<!-- auto-usage pct=<percent> resets=<epoch> -->` (at most every 20 minutes) and compares
  `rate` (measured usage per hour against a reading 1 to 4 hours older) and `pace` (what is
  left per hour until the reset); both are for information only and throttle nothing.
  - below the cap (100 % minus the reserve): `factor=1`, the throughput table applies
    unchanged (`max_parallel` is the table value).
  - less than 3 points below the cap: `finish_only=yes` (rule 5 below): no fan-out, no
    idea agent, a successor only for a hand-back; open work gets finished.
  - usage at or above the cap: `factor=0`, `new_work=no` and `fire=no` for every kind.
    Developer runs then start no backlog entry (developer.md section 4); they still fix red
    deploys and hand-backs, and the reviewer still reviews and merges.
  - When the week resets, usage drops and the next reading lifts all of this again.
- **Reserve exception:** the maintainer released the reserve for the last hours before the
  weekly reset (decided 2026-12-24), so the dated line under the throughput table lowers it.
  The last 2 % let running work finish, because at 100 % every session stops. The exception
  ends at its date or as soon as the ledger shows a usage drop of more than 20 points in that
  period (a limit reset was redeemed); then the reserve row applies again. While the budget
  line shows `reserve=`:
  - `notice=redeem` (printed once, less than 3 points below the cap): ignore it in the exception
    of 2026-12-24, no limit reset is left to redeem. If the maintainer holds one, tell them
    **right away**, not at the end of the run, in one short German message (`post_message`)
    that the weekly usage is almost used up and it is time to redeem the reset.
  - from 90 % usage on: commit and push after every finished step, so nothing is lost if the
    session is cut off.
- **Recalibrating by hand:** the maintainer (or the project coordinator) can post the percentage
  from claude.ai, Settings, Usage as a comment in the newest run ledger (label `auto:ledger`), first
  line `<!-- auto-usage pct=53 -->`. It counts like any reading; runs without a meter reading
  use it. To give the agents more or less room, change the reserve row in the throughput
  table.


## Start budget and run ledger

Every session start counts against the maintainer's account limit of **500 starts per rolling 24
hours**, shared with manual threads. Most starts used to be runs that found nothing ("Nichts
Wichtiges."): several review runs for the same PRs and fan-out runs whose entry a parallel run had
already taken. So a run is only fired when the firing run has already checked that work is waiting
for it, and every fire is written down in the **"Automation run ledger"**: the newest issue with the
label `auto:ledger`, whose number `scripts/run-budget.sh` prints as `ledger=<n>`. GitHub takes at
most 2,500 comments per issue, so the script opens the next one at 2,300. Older ledgers stay as they
are: entries of the last 24 hours count there too. Each entry is one comment whose first line is a
marker:

| Marker | Written by | Meaning |
|---|---|---|
| `<!-- auto-fire kind=dev\|review\|idea run=<id> -->` | any run, right **before** `fire_trigger` | one fired run; counts against the budget |
| `<!-- auto-review-active run=<id> until=<UTC ISO time> -->` | review run | a review run is working (time as `2027-01-02T14:10:00Z`); edit `until` forward (now + 40 min) whenever a review starts or ends, set it to now at the end |
| `<!-- auto-fanout slug=<slug> run=<id> until=<UTC ISO time> -->` | developer run, before a fan-out | backlog entry reserved for the fired run (15 min); the fired run edits it to `auto-fanout taken slug=…` |

Rules for **every** `fire_trigger` (developer, reviewer, idea agent):
1. Check the budget with `scripts/run-budget.sh <dev|review|idea>` (from `origin/master`).
   It reads the ledger, compares it with both "Max fired runs" rows of the throughput
   table (boost or normal by date) and prints e.g.
   `ledger=1300 … fired_60m=3/30 fired_24h=41/300 review_active=1/5 finish_only=no fire=yes`; exit code 1 means
   do **not** fire.
2. If it says `fire=no`: do **not** fire and do not retry; the hourly run or a later run
   picks the work up. This is normal, not an error, and needs no message to the maintainer.
3. **Review** is fired only below "Max review runs in parallel", and next to review runs
   that already work only while an unlocked PR is waiting that no run fired in the last 10
   minutes will take (up to 3 PRs per run without a heartbeat yet; the script checks both for `review`).
   A working run does pick up newly ready PRs itself (reviewer.md section 1), but only once its
   slowest reviewer is back: on 2026-12-25 PRs waited up to 109 minutes next to working runs, while
   one of the 5 places was often free.
4. **Only fire for work that exists now and that nobody holds:** a dev run only for a
   reserved `auto-fanout` entry, an open PR that needs a developer and has no active
   lock (one run per PR, `handback_fires` of `auto-triage.py review --end`), or a red deploy or
   `prod-error` without a fix PR in work or review; a review run only for an unlocked PR with
   `auto:review-requested` whose CI is not red and that has no verdict for its current head SHA yet
   (such a PR only waits for its merge). "Probably more work later" is no reason.
5. **Finishing beats starting:** fan-out and successors leave three tenths of the hourly fires to
   reviews and hand-backs (`auto-triage.py` counts this into `fanout_now` and `successor`). Once `fired_24h` has reached three quarters of the daily
   maximum (`finish_only=yes`), only hand-backs (open PRs that need a developer, red deploy) and reviews are fired;
   no fan-out, no idea agent, and a successor only while a hand-back waits, until the count drops again. The file
   `.automation-finish-only` on `master` forces the same and also `new_work=no`, until it is
   deleted (README, "Pausing").
6. Otherwise post the `auto-fire` comment in the issue `ledger=<n>`, then fire. **If the comment is
   refused, do not fire:** a fire nobody wrote down does not count against the budget. If the fire is
   refused, edit the comment to `auto-fire refused …` (it no longer counts).

Hourly scheduled runs do not write `auto-fire` comments. The ledger is never cleaned by
hand; only the last 24 hours matter, and only comments of the repository owner count. If the newest
ledger is missing, closed or full, or the check itself breaks, the script says `fire=no`, and
`auto-triage.py` then offers no new backlog work either: fire nothing and say so in the final message.

