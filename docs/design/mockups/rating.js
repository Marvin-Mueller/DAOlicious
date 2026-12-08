// Mock-up of the rating per person (ADR 0055, plan docs/plans/auto-2026-12-08-rating-design.md).
// Not shipped code: it rewrites the live recipe page or list in the browser so the mock-up
// uses the real tokens and components. Render: start the app with demo data (skill
// check-ui), open `/recipe/green-haehnchen-reis#vertragen` (states `row`, `sheet`) or `/`
// (state `sort`) at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with
// Playwright `page.evaluate(...)`, in light and dark. The UI texts are German on purpose:
// they are draft wording for the locale files, not code strings. Names are made up.
//   row    "Wie war's?" with tolerance and stars for three people
//   sheet  the edit sheet of one person with both answers
//   sort   the list's filter sheet with the sort "Meiste Sterne"
(() => {
const state = window.MOCK_STATE ?? 'row';
const style = `
<style id="mock-rating">
  .stars { display: flex; flex-basis: 100%; align-items: center; gap: 0; margin: var(--space-1) 0 0 calc(-1 * var(--space-2)); }
  .star-btn { display: inline-grid; place-items: center; width: 44px; height: 44px; padding: 0; border: 0; background: none;
    color: var(--color-line-strong, var(--color-text-2)); cursor: pointer; border-radius: var(--radius-md); }
  .star-btn svg { width: 1.6rem; height: 1.6rem; }
  .star-btn[aria-pressed="true"] { color: var(--color-accent); }
  .star-btn[aria-pressed="true"] svg path { fill: currentColor; }
  .stars__words { margin-left: var(--space-1); font-size: var(--text-sm); color: var(--color-text-2); }
  .tried__row { align-items: start; }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

const icon = (paths) => `<svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const star = icon('<path d="m12 3.5 2.6 5.3 5.9.9-4.3 4.1 1 5.8L12 16.9l-5.2 2.7 1-5.8-4.3-4.1 5.9-.9z" />');
const check = icon('<path d="m5 12.5 4.5 4.5L19 7.5" />');
const cross = icon('<path d="M6 6l12 12" /><path d="M18 6 6 18" />');
const pencil = icon('<path d="M4 20h4L19 9l-4-4L4 16z" /><path d="m13.5 6.5 4 4" />');
const words = n => n === 0 ? '' : n <= 2 ? 'lieber nicht wieder' : n === 3 ? 'geht so' : 'gern wieder';
const stars = (name, n) => `
  <div class="stars" role="group" aria-label="Sterne für ${name}">
    ${[1, 2, 3, 4, 5].map(i => `<button type="button" class="star-btn" aria-pressed="${i <= n}" aria-label="${i} von 5 Sternen für ${name}">${star}</button>`).join('')}
    <span class="stars__words">${words(n)}</span>
  </div>`;

if (state === 'sort') {
  const select = document.getElementById('filter-sort');
  select?.insertAdjacentHTML('beforeend', '<option value="sterne" selected>Meiste Sterne</option>');
  select?.closest('.field')?.insertAdjacentHTML('beforeend', '<p class="hint">Zuerst, was allen am Tisch 4 oder 5 Sterne wert war.</p>');
  const sheet = select?.closest('[popover]');
  sheet?.showPopover();
  select?.scrollIntoView({ block: 'center' });
  return;
}

const section = document.getElementById('vertragen');
section.querySelector('.section__title').textContent = "Wie war's?";
section.querySelector('.tried__hint').textContent = 'Nach dem Essen: Wer hat es vertragen, und wie hat es geschmeckt? Die Ampel bleibt gleich.';
const people = [
  { name: 'Lena', ok: true, date: '7. Dez.', stars: 5 },
  { name: 'Tom', ok: true, date: '7. Dez.', stars: 3 },
  { name: 'Mia', ok: null, stars: 0 },
];
section.querySelector('.tried__list').innerHTML = people.map(p => `
  <li class="tried__row">
    <div class="tried__who">
      <strong class="tried__name">${p.name}</strong>
      ${p.ok === null ? '' : `<span class="tried__state tried__state--ok">${check}Vertragen</span><span class="tried__date">${p.date}</span>`}
      ${stars(p.name, p.stars)}
    </div>
    ${p.ok === null
      ? `<div class="tried__quick"><button type="button" class="btn btn--secondary">${check}Ja</button><button type="button" class="btn btn--secondary">${cross}Nein</button></div>`
      : `<button type="button" class="btn btn--quiet" popovertarget="rating-sheet-${p.name}">${pencil}Ändern</button>`}
  </li>`).join('');

document.body.insertAdjacentHTML('beforeend', `
<div id="rating-sheet-Tom" popover class="sheet" aria-labelledby="rating-sheet-title">
  <div class="sheet__head">
    <h2 id="rating-sheet-title" class="sheet__title">Wie war's für Tom?</h2>
    <button type="button" class="btn btn--quiet" popovertarget="rating-sheet-Tom" popovertargetaction="hide">Abbrechen</button>
  </div>
  <form class="form" onsubmit="return false">
    <fieldset class="field">
      <legend class="field__label">Vertragen?</legend>
      <div class="segmented segmented--fill segmented--radio">
        <label class="segmented__item"><input type="radio" name="t" checked class="visually-hidden" />Vertragen</label>
        <label class="segmented__item"><input type="radio" name="t" class="visually-hidden" />Nicht vertragen</label>
      </div>
    </fieldset>
    <fieldset class="field">
      <legend class="field__label">Geschmeckt?</legend>
      ${stars('Tom', 3)}
    </fieldset>
    <div class="field">
      <label for="rating-note" class="field__label">Notiz (freiwillig)</label>
      <input id="rating-note" class="input" value="etwas fad, nächstes Mal mehr Kräuter" />
    </div>
    <div class="sheet__actions"><button type="submit" class="btn btn--primary btn--block">Speichern</button></div>
  </form>
</div>`);
if (state === 'sheet') document.getElementById('rating-sheet-Tom').showPopover();
else { section.scrollIntoView({ block: 'start' }); window.scrollBy(0, -70); }
})();
