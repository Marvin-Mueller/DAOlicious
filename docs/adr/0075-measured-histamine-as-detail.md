# 0075. Measured histamine contents are a detail under "Why?", never part of the verdict

- Status: accepted
- Date: 2026-12-10

## Context
The histamine rating comes from the SIGHI list (ADR 0016): a tolerance class per food from
clinical experience, not a content figure. Histamine in the same food varies a lot with
ripening, storage and processing, and studies measure it in mg/kg. The maintainer approved
(2026-12-09) adding such measured values next to the SIGHI levels for fish, cheese, cured
sausage and meat and fermented foods, from EFSA 2011 (biogenic amines opinion),
Sánchez-Pérez et al. 2018 and Comas-Basté et al. 2020, on two conditions: SIGHI stays the
tolerance verdict source, and missing data never makes anything greener.

There is no validated threshold for people with histamine intolerance (EFSA 2011: up to 50 mg
per meal caused no symptoms in healthy volunteers; sensitive people react to far less, and
individually). A rule like "under 5 mg per serving is fine" would turn a measured median into
a green light the sources do not give.

## Decision
1. **Data in the knowledge base**: `src/DAOlicious.Knowledge/data/histamine-measured.json`,
   one entry per food group the study measured (group key, source key, samples, median when
   published, mean, min, max in mg/kg), with the canonical names that clearly belong to the
   group, matched against the whole folded name like the dose data (ADR 0028). Only values
   with a sample count; groups with inconsistent figures (chocolate) or contradicting sources
   (avocado) stay out. The sources are open access (CC BY) and public; the file lives in the
   code repo, not in the private data repo.
2. **Ingest stores it on the flag** (`histamine_measured`, optional, no new
   `flags_version`; docs/data-contract.md). Existing rows get it with the automatic
   re-rating (ADR 0019), because the knowledge base is embedded in the hashed scorer.
3. **The verdict never reads it.** `VerdictRule`, `KnowledgeGapRule`, substitutes and doses
   ignore the field. A line without SIGHI data stays a gap ("Ungeprüft", ADR 0074) even when a
   study found no histamine; a SIGHI "avoid" stays "avoid" even when the median is low
   (tomato: SIGHI counts it as a liberator, not for its content).
4. **Shown under the reason** on the recipe page, only when histamine matters for "Today
   for": "Gemessen in Rohmilchkäse: typisch 0,4 mg, höchstens 7,8 mg Histamin pro Portion
   (20 Proben)." Per serving from the stored grams per serving (flags_version 6); without
   them per kg (per litre for drinks). "Typisch" is the median, "im Mittel" the mean where no median is published.
   The food group is named, so a mapped variety ("Parmesan" → raw milk cheese) is visible
   as such.

## Consequences
- Transparency grows without touching the traffic light: the person sees why aged cheese or
  salami is a problem in numbers, and that the spread is wide (median against maximum).
- EFSA 2011 occurrence data (Table 10) came in later as source key `EFSA-BA`, for groups
  the other two sources do not cover; a line keeps one figure, so groups both cover keep the
  CB20 values. Bounded ranges store the upper bound.
- A later use in the rating (for example a "small amounts are fine" switch for histamine)
  needs its own ADR and a published threshold; this ADR does not allow it.

## Alternatives
- **Lower the verdict when the measured value is low**: makes things greener on a group
  value that says nothing about the individual threshold; rejected by the approval's terms.
- **Raise the verdict when the maximum is high**: SIGHI already rates these foods; a second
  source of verdicts would contradict the list in places nobody can explain under "Why?".
- **Store mg per serving only**: loses the per-kg values and the sample count, which the
  line needs to say how sure it is.
