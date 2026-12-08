// Mock-up of restocking the basics (ADR 0068, plan docs/plans/auto-2026-12-08-restock-design.md).
// Not shipped code: it rewrites the live "Zu Hause" page in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), add a few
// items on /einkauf/zuhause (e.g. "Hafercreme", "Laktosefreie Milch", "Reisnudeln"), open it at
// 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. UI texts are German draft wording for the locales.
//   sheet    the item sheet of "Hafercreme" with "Immer im Haus" on and "Nachkaufen ab"
//   absent   "Laktosefreie Milch" used up: a muted row "Nicht da · steht auf der Liste"
//   list     how the restock line reads on the list (own-line markup with a quiet note)
(() => {
const state = window.MOCK_STATE ?? 'sheet';
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-restock">
  .shop-item--absent .shop-item__name { color: var(--color-text-2); }
  .shop-item--absent { background: transparent; }
  .restock-fields { display: grid; gap: var(--space-2); padding-top: var(--space-2); }
  .restock-fields__amount { display: grid; grid-template-columns: 1fr 5rem; gap: var(--space-2); }
</style>`);
const rowOf = (name) => [...document.querySelectorAll('.pantry-item')]
  .find((b) => b.querySelector('.shop-item__name')?.textContent.trim() === name);

if (state === 'sheet') {
  const row = rowOf('Hafercreme');
  const sheet = document.getElementById(row.getAttribute('popovertarget'));
  sheet.querySelector('input[name="amount"]').value = '2';
  sheet.querySelector('input[name="unit"]').value = 'Pack';
  sheet.querySelector('.pantry-sheet__form button[type="submit"]').insertAdjacentHTML('beforebegin', `
    <div class="restock-fields">
      <label class="toggle" for="mock-staple"><span class="toggle__text"><span>Immer im Haus</span>
        <span class="hint">Kommt auf die Liste, sobald es aufgebraucht ist.</span></span>
        <input type="checkbox" role="switch" class="switch" id="mock-staple" checked /></label>
      <label class="field__label" for="mock-below">Nachkaufen ab</label>
      <div class="restock-fields__amount">
        <input id="mock-below" class="input" inputmode="decimal" value="1" aria-describedby="mock-below-hint" />
        <input class="input" value="Pack" disabled aria-label="Einheit" />
      </div>
      <p id="mock-below-hint" class="hint">Leer lassen: erst wenn es aufgebraucht ist.</p>
    </div>`);
  sheet.showPopover();
} else if (state === 'absent') {
  const row = rowOf('Laktosefreie Milch');
  row.classList.add('shop-item--absent');
  row.querySelector('.pantry-item__since').textContent = 'Nicht da · steht auf der Liste';
  row.closest('ul').append(row.closest('li'));
  row.scrollIntoView({ block: 'center' });
} else {
  // The list half: replace the pantry rows by one list line as the list renders own lines.
  document.querySelectorAll('.shop-views .segmented__item').forEach((a, i) => (i === 0 ? a.setAttribute('aria-current', 'page') : a.removeAttribute('aria-current')));
  document.querySelector('.shop-add')?.remove();
  const groups = document.querySelector('.shop-groups');
  groups.innerHTML = `
  <section class="shop-group"><h2 class="shop-group__title">Milchprodukte</h2>
    <ul class="list shop-list"><li><label class="shop-item">
      <input type="checkbox" class="shop-item__check" />
      <span class="shop-item__body"><span class="shop-item__name">Laktosefreie Milch</span>
      <span class="shop-item__note">Nachkaufen</span></span></label></li>
    <li><label class="shop-item">
      <input type="checkbox" class="shop-item__check" />
      <span class="shop-item__body"><span class="shop-item__name">Hafercreme</span><span class="shop-item__qty">250 ml</span>
      <span class="shop-item__note shop-item__note--swap">statt Rahm für Ben</span></span></label></li></ul></section>`;
}
})();
