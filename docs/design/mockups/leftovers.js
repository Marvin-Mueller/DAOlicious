// Mock-up of recipe from leftovers (ADR 0048, plan
// docs/plans/auto-2026-12-08-leftover-recipes-design.md). Not shipped code: it rewrites the
// live recipe list in the browser so the mock-up uses the real tokens and components.
// Render: start the app with demo data (skill check-ui), open / at 390 px, set
// `window.MOCK_STATE` and evaluate this file, e.g. with Playwright `page.evaluate(...)`, in
// light and dark. The UI texts are German on purpose: they are draft wording for the locale
// files, not code strings.
//   filter  /: filter sheet open, "Ich habe noch" with three chips (28b)
//   list    /: list ranked by what is at home, "Hast du" and "Fehlt" on each row (28b)
//   empty   /: nothing uses those leftovers, offer to build a draft (28c)
(() => {
const state = window.MOCK_STATE ?? 'list';
const x = `<svg class="icon chip-input__x" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18"></path><path d="m6 6 12 12"></path></svg>`;
const plus = `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14"></path><path d="M5 12h14"></path></svg>`;
const style = `
<style id="mock-leftovers">
  .row__have { color: var(--color-text-2); }
  .row__have b { font-weight: 600; color: var(--color-text); }
  .leftover-bar { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2); margin-block: var(--space-3); }
  .leftover-bar__label { color: var(--color-text-2); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);
const chips = ['Zucchini', 'Reis', 'Hähnchen'];
const chip = (w) => `<label class="chip chip-input__chip"><input type="checkbox" name="habe" value="${w}" checked class="visually-hidden" /><span>${w}</span>${x}</label>`;

if (state === 'filter') {
  const sheet = document.getElementById('filter-sheet');
  const first = sheet.querySelector('fieldset.field, .field');
  first.insertAdjacentHTML('beforebegin', `
<div class="chip-input" data-chip-input>
  <p id="habe-label" class="field__label">Ich habe noch</p>
  <div class="chip-choices chip-input__chips" role="group" aria-labelledby="habe-label">${chips.map(chip).join('')}</div>
  <div class="chip-input__add">
    <input id="habe-input" class="input" placeholder="z. B. Spinat" aria-labelledby="habe-label" />
    <button type="button" class="icon-btn" aria-label="Hinzufügen">${plus}</button>
  </div>
  <p class="hint">Rezepte, die am meisten davon brauchen, kommen zuerst. Grundzutaten wie Salz, Pfeffer, Öl und Gewürze zählen nicht als fehlend.</p>
</div>`);
  sheet.showPopover();
}

// Coverage per demo recipe for "Zucchini, Reis, Hähnchen" (what 28b computes from the
// stored canonical names; lines stamped `basic` at ingest (ADR 0044) never count as missing).
const rows = {
  '/recipe/green-haehnchen-reis': { have: 'Hähnchen, Reis', missing: 'Fehlt: Ingwer' },
  '/recipe/yellow-pasta-cremefraiche': { have: 'Zucchini', missing: 'Fehlt: Pasta, Crème fraîche' },
};

if (state === 'list' || state === 'empty') {
  const list = document.querySelector('.recipe-list');
  const bar = `<div class="leftover-bar" role="group" aria-label="Ich habe noch"><span class="leftover-bar__label">Ich habe noch:</span>${chips.map(chip).join('')}</div>`;
  list.insertAdjacentHTML('beforebegin', bar);
  document.querySelector('.leftover-bar').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -16);
  if (state === 'list') {
    const items = [...list.children];
    for (const li of items) {
      const a = li.querySelector('a.row');
      const r = rows[new URL(a.href).pathname];
      if (!r) { li.remove(); continue; }
      a.querySelector('.row__time')?.remove();
      a.querySelector('.row__flags')?.remove();
      a.querySelector('.row__meta').insertAdjacentHTML('beforeend', `<span class="row__have">Hast du: <b>${r.have}</b> · ${r.missing}</span>`);
    }
    // Most of what is at home first.
    const first = list.querySelector('a[href="/recipe/green-haehnchen-reis"]')?.closest('li');
    if (first) list.prepend(first);
    document.querySelector('.list-footer').textContent = '2 Rezepte brauchen etwas davon';
  } else {
    list.outerHTML = `
<div class="empty">
  <p class="empty__title">Kein Rezept braucht das</p>
  <p class="empty__text">Keines deiner Rezepte enthält Zucchini, Reis oder Hähnchen und passt allen am Tisch.</p>
  <a href="#" class="btn btn--primary">Rezept daraus entwerfen</a>
  <p class="hint">Die KI schreibt einen Entwurf, der wie jedes Rezept bewertet wird. Du prüfst ihn, bevor er gespeichert wird.</p>
  <a href="#" class="btn btn--quiet">Filter zurücksetzen</a>
</div>`;
    document.querySelector('.list-footer')?.remove();
  }
}
})();
