# Bringing back a missed dish: a version that suits, better after every cooking

> How the feature works and why (big idea picked by the maintainer on 2026-12-24).

## What it does

Somebody misses a dish they no longer tolerate. The app drafts a version that suits the party
of "Today for" and stays as close to the original as it can. After cooking it asks what was
still missing and drafts the next version from that, until it tastes like it used to.

## Where it lives

- **Start:** in the recipe list, when a searched dish finds nothing that suits (no other filter
  set), and on a recipe that does not suit, above the alternatives (`ComebackOffer`), unless it is
  a version of a missed dish itself: that one has "Next version". Also by name on the
  pages of the round button (`/scan`, `/import`), folded below the ways in (`ComebackAdd`). Only with a
  Claude key and for a party that avoids something.
- **Check:** the ordinary draft page, with a short list of what stands in for what or what is
  new. Saving rates the draft like any recipe.
- **What was missing:** the cooking mode's last screen and the section "Version n" of the recipe
  page (`ComebackAsk`): six chips and own words. "Tastes like it used to" ends the asking; the
  section still offers a next version.
- **Earlier versions:** in the same section, each with what it lacked and a way back.

## How it works

1. **One recipe, its text is the current version.** The next version replaces the text under
   the same recipe id, so stars, photos, plan and diary stay. The texts before it are kept in
   `recipe-extras.json` (`RecipeExtras.Comeback`), six at most, with their numbers.
2. **An import draft, not a written variant.** A dish that does not suit has no adapted view
   ([ADR 0034](../adr/0034-recipe-variants.md)): rebuilding a defining ingredient makes another
   dish. So it is a recipe of its own, origin `generated`, made by the job that also drafts from
   leftovers (`generate.json` with `dish`, `bring_back.py`).
3. **What goes to the model:** the dish's name, restriction keys, portions, the ingredient lines
   of the recipe that does not suit, the version cooked last and what was missing in this and
   earlier versions. The app never adds names or profiles; the dish and the words go as typed.
4. **Rated once before the person sees it.** The ingest scores the draft; lines that certainly
   clash with a restriction go back to the model one time, with the substitute the knowledge base
   knows. The correction counts only when fewer lines clash. This steers the draft and decides
   nothing: the verdict comes from the runtime rule after saving, with each person's settings.
5. **What a draft means travels beside it** (`comeback.json`). The recipe id is set only when the
   draft is saved, so an unsaved next version stays in the list of open drafts, and the replaced
   text is the one that stands at that moment. If the recipe was deleted meanwhile, the draft
   becomes a new one. A draft counts once: when it is saved or being saved, its page leads to
   the recipe or to the running job, so an old page cannot bring back an old text. Other text
   sent from such a page stays there (`unsaved.json`), with a line that it is not in the recipe;
   when the running save fails, the draft opens with it.
   What was missing carries the number of the version it was said about: when another draft
   made a newer version meanwhile, that one does not inherit it.
6. **A recipe another household has too keeps its text.** Its row is stored once (ADR 0036) and the
   ingest refuses to replace it, so the next version becomes a recipe of its own that carries the
   earlier versions on. The section says so before anybody asks for one.
7. **Going back adds a version.** Version 1 brought back becomes version 3; nothing is lost.
   It is rated anew by the normal save job, without the model.

## Limits

- Five drafts per household and day, shared with drafts from leftovers.
- The first draft stands when the scorer fails or a correction does not answer in time. The
  correction gets only the time the job has left and is not repeated.
- German texts first, translated after saving like any recipe.

## Rejected alternatives

- **A page of its own for missed dishes:** the wish comes up while searching or in front of a red
  recipe, and the result is a recipe.
- **A new recipe per version:** fills the list with near copies and splits stars and diary.
- **A correction loop until nothing clashes:** cost and waiting time without a limit; what is
  left shows as substitutes or a red verdict after saving.
