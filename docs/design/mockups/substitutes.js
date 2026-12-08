// Mock-up of the substitute sheet and the household learning (ADR 0056, plan
// docs/plans/auto-2026-12-08-substitutes-design.md). Not shipped code: it rewrites the live
// recipe page in the browser so the mock-up uses the real tokens and components. Render:
// start the app with demo data (skill check-ui), open `/recipe/yellow-pasta-cremefraiche`
// at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are draft
// wording for the locale files, not code strings. Names are made up.
//   sheet  the "why" row's substitute as a button, its sheet open (36b)
//   learn  "Wie war's?" with the question "Hat's geklappt?" per substitute (36c)
(() => {
const state = window.MOCK_STATE ?? 'sheet';
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-substitutes">
  .swap-link { font: inherit; font-weight: 600; color: inherit; background: none; border: 0; padding: 0;
    min-height: 44px; text-decoration: underline; text-decoration-color: var(--color-line-strong);
    text-underline-offset: 3px; cursor: pointer; }
  .swap-link:hover, .swap-link:focus-visible { text-decoration-color: currentColor; }
  .facts { display: grid; grid-template-columns: max-content 1fr; gap: var(--space-2) var(--space-3); margin: 0 0 var(--space-4); }
  .facts dt { color: var(--color-text-2); font-size: var(--text-sm); padding-top: 2px; }
  .facts dd { margin: 0; }
  .swap-sheet__group { margin: var(--space-4) 0 var(--space-2); font-size: var(--text-sm); font-weight: 600; color: var(--color-text-2); }
  .swap-sheet__others { list-style: none; margin: 0; padding: 0; display: grid; gap: var(--space-2); }
  .swap-sheet__others li { display: grid; gap: 2px; }
  .swap-sheet__fit { color: var(--color-text-2); font-size: var(--text-sm); }
  .swap-worked { margin-top: var(--space-4); }
  .swap-worked__question { display: block; color: var(--color-text-2); font-size: var(--text-sm); }
</style>`);

const icon = (paths) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const check = icon('<path d="m5 12.5 4.5 4.5L19 7.5" />');
const cross = icon('<path d="M6 6l12 12" /><path d="M18 6 6 18" />');
const tag = icon('<path d="M3 12V4a1 1 0 0 1 1-1h8l9 9-9 9z" /><circle cx="7.5" cy="7.5" r="1.2" />');

if (state === 'sheet') {
  // 36b: the substitute's name opens the sheet.
  const row = [...document.querySelectorAll('.why__item')].find(li => li.textContent.includes('Kokosmilch'));
  const name = row?.querySelector('.why__head > strong:last-of-type');
  name?.replaceWith(Object.assign(document.createElement('button'), {
    className: 'swap-link', type: 'button', textContent: 'Kokosmilch (vollfett)',
  }));
  document.body.insertAdjacentHTML('beforeend', `
<div id="swap-sheet" popover class="sheet" aria-labelledby="swap-sheet-title">
  <div class="sheet__head">
    <h2 id="swap-sheet-title" class="sheet__title">Kokosmilch statt Crème fraîche</h2>
    <button type="button" class="btn btn--quiet" popovertarget="swap-sheet" popovertargetaction="hide">Schliessen</button>
  </div>
  <dl class="facts">
    <dt>Menge</dt><dd>gleiche Menge</dd>
    <dt>Wofür</dt><dd>nur in Saucen</dd>
    <dt>Geschmack</dt><dd>kaum anders</dd>
    <dt>Bringt mit</dt><dd>nichts, was euch stört</dd>
    <dt>Hinweis</dt><dd>Bindet gut in Saucen, leicht kokosiger Eigengeschmack; auch histaminfrei.</dd>
  </dl>
  <p class="product-hint">${tag}<span>Vollfett, ohne Verdickungsmittel</span></p>
  <h3 class="swap-sheet__group">Andere Möglichkeiten</h3>
  <ul class="swap-sheet__others">
    <li><span>Laktosefreie Crème fraîche</span><span class="swap-sheet__fit">passt nicht für Lena (Histamin)</span></li>
    <li><span>Hafer-Cuisine</span><span class="swap-sheet__fit">passt für alle</span></li>
  </ul>
  <h3 class="swap-sheet__group">Bei euch</h3>
  <p>2× geklappt, 1× nicht</p>
</div>`);
  document.getElementById('swap-sheet').showPopover();
  return;
}

// 36c: "Wie war's?" (ADR 0055) gets one row per substitute the party cooked with.
const section = document.getElementById('vertragen');
section.querySelector('.section__title').textContent = "Wie war's?";
section.querySelector('.tried__list').insertAdjacentHTML('afterend', `
<ul class="tried__list swap-worked" aria-label="Ersatz">
  <li class="tried__row">
    <div class="tried__who">
      <strong class="tried__name">Kokosmilch statt Crème fraîche</strong>
      <span class="swap-worked__question">Hat der Ersatz geklappt?</span>
    </div>
    <div class="tried__quick" role="group" aria-label="Hat der Ersatz Kokosmilch geklappt?">
      <button type="button" class="btn btn--secondary">${check}Ja</button>
      <button type="button" class="btn btn--secondary">${cross}Nein</button>
    </div>
  </li>
</ul>
<p class="hint">Geschmack und Kochen, nicht das Vertragen. Was bei euch klappt, kommt beim nächsten Mal zuerst.</p>`);
section.scrollIntoView({ block: 'start' });
window.scrollBy(0, -70);
})();
