// Mock-up of "Unsere Fassung" (ADR 0062, plan docs/plans/auto-2026-12-08-our-version-design.md).
// Not shipped code: it rewrites the live pages in the browser so the mock-up uses the real
// tokens and components. Render: start the app with demo data (skill check-ui), open
// `/recipe/yellow-kartoffelgratin` (states switch, changed) or
// `/recipe/yellow-kartoffelgratin/bearbeiten` (state edit) at 390 px, set `window.MOCK_STATE`
// and evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI
// texts are German on purpose: they are draft wording for the locale files, not code strings.
//   switch   "Unsere · Angepasst" with the summary and the quiet "Original ansehen" link
//   changed  the same, the summary also says that the original changed since then (one link)
//   edit     the edit page of an imported recipe: a hint above the save button, which writes our version
(() => {
const state = window.MOCK_STATE ?? 'switch';

if (state === 'edit') {
  const save = [...document.querySelectorAll('button[type=submit]')].find(b => b.textContent.includes('Speichern'));
  if (!save) { return 'no save button: open the edit page'; }
  save.textContent = 'Als unsere Fassung speichern';
  save.insertAdjacentHTML('beforebegin', '<p class="hint">Das Original bleibt erhalten und ist auf der Rezeptseite einen Tipp entfernt.</p>');
  return 'ok';
}

const title = document.querySelector('.recipe__title');
const adapt = document.querySelector('.adapt');
if (!title || !adapt) { return 'no adapt switch: open a yellow recipe'; }
title.textContent = 'Unser Kartoffelgratin';
const base = location.pathname;
adapt.innerHTML = `
  <nav class="segmented segmented--fill adapt__switch" aria-label="Fassung">
    <a href="${base}?fassung=unsere#fassung" class="segmented__item">Unsere</a>
    <a href="${base}#fassung" class="segmented__item" aria-current="page">Angepasst</a>
  </nav>
  <p class="hint adapt__summary">Unsere Fassung: 2 Zutaten und 1 Schritt geändert. Für Standard: 1 Zutat ersetzt.
    ${state === 'changed' ? 'Das Original wurde seither geändert.' : ''}
    <a href="${base}?fassung=original#fassung">Original ansehen</a></p>`;
return 'ok';
})();
