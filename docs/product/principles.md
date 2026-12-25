# Principles

Standing product requirements for every change. Deliberately short (one page at most):
work new requirements into a fitting item instead of appending them, move details into
`docs/design/README.md` or the skills and only link them here.
Feature wishes go into `docs/automation/ideas.md`, operations and cost into `CLAUDE.md`.

1. **Accuracy is the heart of it** (2026-12-06). Precise detection of intolerances is the
   unique selling point; the rating and the "why" are at the centre. Honest over reassuring:
   a recipe with a line we have no data on is never „Passt“, it is yellow „Ungeprüft“ and names
   the line (2026-12-09, ADR 0074). Three colours and the labels Passt / Mit Anpassung /
   Passt nicht stay; „Ungeprüft“ is the only other label.
2. **Inviting, intuitive, elegant, with character** (2026-12-06). Good apps as a
   reference, not as a template; no generic template look. Phone first, but still use desktop width
   (2026-12-07). Patterns seen in other apps (wishes 49a to 49l) are never copied one to
   one: aim for the most practical and appealing UI for our own use cases
   (rating, substitutes, cooking for several people) and drop or change whatever does not
   serve them (2026-12-10).
3. **Large scope, still clear at a glance** (2026-12-06). Frequent things on top, rare
   things collapsed or behind search; dependent things only visible when they matter. Whatever
   is not the page's main task takes one line until it is tapped (2026-12-25). New households
   start with the core; the rest joins when it has something to show, already set up, and can be
   had at once (2026-12-25, `docs/features/feature-areas.md`). What protects never waits. Say
   everything once, only what matters for the decision, no duplicates. Navigation shows
   places; actions (import, re-rate) sit where they are needed (2026-12-07). New features
   are never bolted on: when they do not fit, adapt navigation, design and architecture
   first, so the app looks as if it had been planned with them (2026-12-08).
4. **Every control is instantly recognisable** (2026-12-07). Switches with a knob and a
   clear off state, buttons look like buttons; platform conventions instead of custom
   widgets.
5. **Flawless** (2026-12-07). No flicker, no visible reloads, no layout jumps; everything
   as error-free as possible.
6. **Texts precise, short, from the person's point of view** (2026-12-07). Same thing,
   same word (glossary). Notes like the disclaimer are subtle, not on every page.
   **Show, don't write** (2026-12-25): a picture, symbol, bar, ring or motion comes before
   words, always, also on empty pages; what protects someone keeps its words. When
   something happens, it moves. The rules: `docs/design/README.md`, "Direction" and "Motion".
7. **Transparent towards the maintainer** (2026-12-07). Never drop anything silently
   (`rejected.md`), report helpful external tools, otherwise no spam.
8. **Always the newest .NET** (2026-12-07). Newest major, even without long-term support
   (STS); switch soon after release (November), at the latest before end of support, and
   use current language features. Version in one place: `Directory.Build.props`.
