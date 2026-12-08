// Mock-up of budget planning (ADR 0044, plan docs/plans/auto-2026-12-08-budget-design.md).
// Not shipped code: it rewrites the live recipe page and week plan in the browser so the
// mock-up uses the real tokens and components. Render: start the app with demo data (skill
// check-ui), open the page at 390 px (for `week` and `sheet` first tap "Woche füllen" so the
// week has dishes), set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are
// draft wording for the locale files, not code strings. Amounts are made up.
//   recipe   /recipe/yellow-pasta-cremefraiche: cost line under "Auf die Einkaufsliste"
//   week     /woche: cost and budget line under the dates
//   over     /woche: the same line over the budget
//   sheet    /woche: budget sheet open
(() => {
const state = window.MOCK_STATE ?? 'recipe';
const style = `
<style id="mock-budget">
  .cost-line { margin-top: var(--space-2); font-size: var(--text-sm); color: var(--color-text-2); font-variant-numeric: tabular-nums; }
  .plan-budget { display: flex; flex-wrap: wrap; align-items: center; column-gap: var(--space-3); margin-top: var(--space-1); font-size: var(--text-sm); color: var(--color-text-2); font-variant-numeric: tabular-nums; }
  .plan-budget strong { color: var(--color-text); font-weight: var(--weight-medium); }
  .plan-budget a { display: inline-flex; align-items: center; min-height: var(--tap-min); color: var(--color-text); text-decoration: underline; text-underline-offset: 0.2em; }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

if (state === 'recipe') {
  const shop = [...document.querySelectorAll('button')].find(b => /Auf die Einkaufsliste/.test(b.textContent));
  const form = shop.closest('form') ?? shop;
  form.insertAdjacentHTML('afterend', `<p class="cost-line">Einkauf ca. 14.30 · 2 Zutaten ohne Preis</p>`);
  shop.scrollIntoView({ block: 'center' });
}

if (state === 'week' || state === 'over' || state === 'sheet') {
  const line = state === 'over'
    ? `<span><strong>Einkauf ca. 132.70</strong>, 12.70 über dem Budget</span>`
    : `<span><strong>Einkauf ca. 86.40</strong> von 120 Budget</span>`;
  document.querySelector('.page-subtitle').insertAdjacentHTML('afterend', `
<p class="plan-budget">${line}<a href="#" popovertarget="plan-budget-sheet" aria-label="Budget ändern">Ändern</a></p>
<div id="plan-budget-sheet" popover class="sheet" aria-labelledby="plan-budget-title">
  <div class="sheet__head">
    <h2 id="plan-budget-title" class="sheet__title">Budget pro Woche</h2>
    <button type="button" class="btn btn--quiet" popovertarget="plan-budget-sheet" popovertargetaction="hide">Fertig</button>
  </div>
  <form class="form" onsubmit="return false">
    <div class="field">
      <label for="plan-budget-amount" class="field__label">Betrag</label>
      <input id="plan-budget-amount" name="betrag" class="input" inputmode="decimal" autocomplete="off" value="120" />
    </div>
    <p class="hint">Gilt für jede Woche. Gezählt wird der zuletzt bezahlte Preis pro Artikel, Grundzutaten wie Salz und Öl nicht.</p>
    <div class="sheet__actions">
      <button type="submit" class="btn btn--primary">Speichern</button>
      <button type="button" class="btn btn--quiet">Kein Budget</button>
    </div>
  </form>
</div>`);
  if (state === 'sheet') document.getElementById('plan-budget-sheet').showPopover();
  window.scrollTo(0, 0);
}
})();
