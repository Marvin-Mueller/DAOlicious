# 0006. "Today for": choosing people and groups

- Status: accepted
- Date: 2026-12-07

## Context
So far the rating applied either to one person or to "everyone together".
In everyday life the whole household does not always eat along (the person with
histamine intolerance is not there, for example), or guests join. You want to
choose quickly whom you cook for today, and for frequent parties have a saved
preselection (group) including a default. Later, tastes should count too.

## Decision
- **Selection = set of people.** `VerdictRule.Evaluate(flags, audience)` already rates
  for any number of people today (an ingredient counts as soon as it is problematic for
  anyone). Traffic light, filters, "Why?" and substitute suggestions thus automatically
  follow exactly this set. No new rating logic.
- **Groups** (`CookingGroup` in the domain: name, members, `IsDefault`) live
  as user configuration in `groups.json` next to `profiles.json`, not in the
  recipe DB. At most one group is the default. Group ids start with `g-`,
  so a selection key can mix people and groups.
- **Selection key** `alle` | `g-…` | `id1,id2`: in the cookie `dao-fuer` and in the
  API parameter `?profile=`. Unknown ids are ignored.
- **The day's selection expires** at 04:00 local time (`Daolicious:TimeZone`, default
  `Europe/Zurich`). After that the default group applies, without a default group
  "everyone together". That is the safe direction: you do not accidentally get stuck on
  a milder selection. Since 2027-01-02 the week plan and the habit add people to that start, never
  take any away ([features/today-for.md](../features/today-for.md)).
- **Interaction:** "Today for" chips above the recipe list and below the traffic light on the
  recipe page; a tap toggles a person or selects a group (GET form
  with submit buttons, without JS). At least one person stays selected. Groups
  are managed under settings. Person chips are independent of groups: you
  can add someone to the group and choose entirely without groups.
- **Visitors:** "+ Guest" opens a bottom sheet (native popover). Name and the two
  switches are enough; the guest is stored as a normal `PersonProfile` (and thereby
  automatically gets future diets/allergies) and is selected for today right away.
  *Replaced:* "+ Person" took the place of the guest sheet. It opens the page of a new person
  and brings them to today's table after saving. The switch "Part of the household" starts
  off there, so a visitor does not join the household by accident.
- **Who is in the household:** the default group, if there is one. Without one it is everybody
  except the people whose switch "Part of the household" is off. That answer is stored on the
  person (`PersonProfile.Visitor` in `profiles.json`; missing means no). "Everyone together" leaves
  people with that mark out, with or without a default group: they count only where they are named or in a group.
  Switching it off used to create a default group with everybody else. That changed whom signed-in
  people start the day with (ADR 0015: alone, or with the default group they are in), so it no
  longer does.
- **When the mark changes:** only when somebody really joins or leaves the household, by the switch
  on their page or on the page of the default group (joining clears it, being unticked there sets it).
  Making another or a first group the default marks nobody: it changes who is chosen every day, not
  who counts for "everyone together". People who were
  outside the default group before the mark existed have none, so "everyone together" still counts
  them, although their switch is off. Saving their page without touching the switch keeps it that way:
  meals planned for everyone must not lose their rating silently. When the last person without the
  mark is deleted, the visitors left become the household and lose it in the same step. A default
  group whose members are all deleted no longer decides who is in the household
  (`CookingGroup.Household`).
- **No reload:** the chip forms carry `data-enhance`; Blazor sends them via
  fetch, follows the redirect and patches the page. Without JS it stays a
  normal form.

## Tastes (stage 1 built 2026-12-07)
Tastes belong, like intolerances, to the **person** (`PersonProfile`), not to the
group; a selection unites them like the intolerances. Planned split that
keeps the basic rule from ADR 0001:
- Ingest stores the canonical ingredient names per recipe (and possibly tags such as
  "spicy", "meat") as a precomputed field.
- The profile gets e.g. `Dislikes` (canonical ingredients) and `Diet`.
- Runtime only compares sets: the recipe contains a disliked ingredient → a notice of its own
  ("Robin doesn't like olives", with a substitute if known), **separate from the
  traffic light**. The traffic light stays a statement about tolerability, taste is a
  second axis and does not mix with it.

Stage 1: `PersonProfile.Dislikes` (the
person's own words) and the pure `TasteRule` in the domain. The canonical names were already
stored per recipe line (`ingredients_json`), so the ingest did not change. Diet went into
`IntoleranceSettings` instead (ADR 0007), because it does change the verdict.

## Consequences
- The recipe DB stays unchanged; no re-ingest needed.
- Without a selection, the API (extension) also follows the default group.
- The selection changes via GET (`/for/choose`), so a tap works without JS. A
  foreign page could switch it via a link; the cookie only holds a preference, and
  the traffic light always visibly shows whom it applies to. Switch to POST for public
  operation.
- Groups without (known) members are not saved.
- Old `dao-profile` cookies are no longer read; choose again once.

## Rejected alternatives
- **Groups in the same JSON as the people:** would have forced a new file format with
  migration; two small files stay backward compatible.
- **Remember the selection permanently:** convenient, but risky when the person with the
  stricter intolerance eats along again the next day.
- **Selection in the header as a dropdown:** a native select can only hold one
  person; a sheet would need JS. Chips directly at the list are faster.
