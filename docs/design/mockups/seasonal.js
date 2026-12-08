// Mock-up of seasonal and regional (ADR 0039, plan
// docs/plans/auto-2026-12-08-seasonal-design.md). Not shipped code: it rewrites the live
// recipe list and recipe page in the browser so the mock-up uses the real tokens and
// components. Render: start the app with demo data (skill check-ui), open the page at 390 px,
// set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright `page.evaluate(...)`,
// in light and dark. The UI texts are German on purpose: they are draft wording for the
// locale files, not code strings.
//   list     /: "Saison" meta item on in-season rows
//   filter   /: filter sheet open with the "In Saison" toggle on
//   recipe   /recipe/yellow-pasta-cremefraiche: leaf on the in-season line and the hint
// Rendered as if it were July: zucchini (the pasta's defining line) is in season June to September.
(() => {
const state = window.MOCK_STATE ?? 'list';
// Proposed icon `leaf` for Icon.razor (same stroke style as the other icons).
const leaf = (cls = '') => `<svg class="icon ${cls}" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="M5 19c0-8 5-13 14-14 0 9-5 14-13 14"></path><path d="M5 19c3-4 6-7 10-9"></path></svg>`;
const style = `
<style id="mock-seasonal">
  .row__season { display: inline-flex; align-items: center; gap: var(--space-1); color: var(--color-text-2); }
  .row__season .icon, .ingredients__season .icon { width: 0.875rem; height: 0.875rem; }
  .ingredients__season { display: inline-flex; vertical-align: -0.1em; margin-inline-start: var(--space-1); color: var(--color-text-2); }
  .season-hint { display: flex; align-items: center; gap: var(--space-2); }
  .season-hint .icon { width: 1.1em; height: 1.1em; flex: none; }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

const meta = `<span class="row__season">${leaf()}Saison</span>`;
// Demo: only the zucchini pasta has a seasonal defining line (zucchini, June to September).
const inSeason = ['/recipe/yellow-pasta-cremefraiche'];

if (state === 'list' || state === 'filter') {
  for (const row of document.querySelectorAll('a.row')) {
    if (inSeason.includes(new URL(row.href).pathname)) row.querySelector('.row__time')?.insertAdjacentHTML('afterend', meta);
    else if (state === 'filter') row.remove();
  }
  if (state === 'list') document.querySelector('.row__season')?.closest('a.row').scrollIntoView({ block: 'center' });
}

if (state === 'filter') {
  const fav = document.querySelector('label[for="filter-favorites"]');
  fav.insertAdjacentHTML('beforebegin', `
<label class="toggle" for="filter-season">
  <span class="toggle__text"><span>In Saison</span><span class="toggle__hint">Hauptzutaten gerade frisch aus der Schweiz</span></span>
  <input type="checkbox" role="switch" class="switch" id="filter-season" name="saison" value="1" checked />
</label>`);
  document.getElementById('filter-sheet').showPopover();
  document.getElementById('filter-season').scrollIntoView({ block: 'center' });
}

if (state === 'recipe') {
  const line = [...document.querySelectorAll('.ingredients__item')].find(li => /Zucchini/i.test(li.textContent));
  // Wrap the line's text with the mark, so the mark stays on the same row as the text.
  const label = line.querySelector('label.check');
  const text = [...label.childNodes].find(n => n.nodeType === Node.TEXT_NODE && n.textContent.trim());
  const span = document.createElement('span');
  span.textContent = text.textContent.trim();
  span.insertAdjacentHTML('beforeend', `<span class="ingredients__season">${leaf()}<span class="visually-hidden">Gerade Saison</span></span>`);
  text.replaceWith(span);
  document.querySelector('.ingredients').insertAdjacentHTML('afterend', `<p class="hint season-hint">${leaf()}Gerade Saison in der Schweiz</p>`);
  document.querySelector('.ingredients').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -160);
}
})();
