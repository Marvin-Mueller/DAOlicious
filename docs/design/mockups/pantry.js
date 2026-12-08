// Mock-up of the pantry "Zu Hause" (ADR 0040, plan docs/plans/auto-2026-12-08-pantry-design.md).
// Not shipped code: it rewrites the live shopping list in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), put two
// recipes on the list and tick a few lines, open /einkauf at 390 px, set `window.MOCK_STATE`
// and evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI
// texts are German on purpose: they are draft wording for the locale files, not code strings.
//   list     /einkauf: "Liste · Zu Hause" switch, ticked lines "Einräumen" into "Zu Hause"
//   home     /einkauf/zuhause: what is at home by department, opened hints, cook-from-home link
//   cooked   after cooking: sheet "Was ist aufgebraucht?" (amounts out, ask where unsure)
(() => {
const state = window.MOCK_STATE ?? 'list';
const icon = (d) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
const clock = icon('<circle cx="12" cy="12" r="9"></circle><path d="M12 7v5l3 2"></path>');
const chevron = icon('<path d="m9 18 6-6-6-6"></path>');
const plus = icon('<path d="M12 5v14M5 12h14"></path>');

const switcher = (home) => `
<nav class="segmented segmented--fill pantry-switch" aria-label="Einkauf">
  <a href="/einkauf" class="segmented__item" ${home ? '' : 'aria-current="page"'}>Liste</a>
  <a href="/einkauf/zuhause" class="segmented__item" ${home ? 'aria-current="page"' : ''}>Zu Hause · 9</a>
</nav>`;

const header = document.querySelector('.page-header');

if (state === 'list') {
  header.insertAdjacentHTML('afterend', switcher(false));
  const done = document.querySelector('details.shop-done');
  done.open = true;
  const remove = done.querySelector('form[action="/einkauf/erledigte-entfernen"]');
  remove.outerHTML = `
<div class="pantry-putaway">
  <button type="button" class="btn btn--secondary"><span>Einräumen</span></button>
  <p class="hint">Kommt unter „Zu Hause“, mit Menge und Datum. Beim Kochen zieht die App ab, was das Rezept braucht.</p>
  <button type="button" class="btn btn--quiet btn--sm">Nur entfernen</button>
</div>`;
  done.querySelector('.pantry-putaway').scrollIntoView({ block: 'center' });

}

const row = (name, qty, meta, warn) => `
<li>
  <button type="button" class="shop-item pantry-item" aria-haspopup="dialog">
    <span class="shop-item__body">
      <span class="shop-item__name">${name}</span>
      ${qty ? `<span class="shop-item__qty">${qty}</span>` : ''}
      ${meta ? `<span class="pantry-item__meta">${meta}</span>` : ''}
      ${warn ? `<span class="pantry-item__hint">${clock}${warn}</span>` : ''}
    </span>
    <span class="pantry-item__chevron">${chevron}</span>
  </button>
</li>`;

const group = (title, rows) => `
<section class="shop-group">
  <h2 class="shop-group__title">${title}</h2>
  <ul class="list shop-list">${rows.join('')}</ul>
</section>`;

if (state === 'home' || state === 'cooked') {
  header.querySelector('.page-title').textContent = 'Zu Hause';
  header.querySelector('.page-header__tools')?.remove();
  const sub = header.querySelector('.page-subtitle');
  if (sub) sub.textContent = '9 Sachen, 2 davon offen';
  let next = header.nextElementSibling;
  while (next && !next.matches('[popover], script, footer')) { const n = next.nextElementSibling; next.remove(); next = n; }
  header.insertAdjacentHTML('afterend', `
${switcher(true)}
<form class="shop-add" onsubmit="return false">
  <label for="pantry-add" class="visually-hidden">Was ist zu Hause?</label>
  <input id="pantry-add" class="input" placeholder="Was ist zu Hause?" autocomplete="off" />
  <button type="button" class="btn btn--secondary shop-add__btn" aria-label="Hinzufügen">${plus}</button>
</form>
<a href="/?zuhause=1" class="row pantry-cook">
  <span class="row__body"><span class="row__title">Kochen mit dem, was da ist</span><span class="row__meta">3 Rezepte passen für Standard, 1 fast</span></span>
  <span class="row__chevron">${chevron}</span>
</a>
<div class="shop-groups">
${group('Milchprodukte und Käse', [
    row('Bergkäse', '200 g', 'offen seit Do', 'Seit 5 Tagen offen: gereift und offen steigt Histamin. Bald aufbrauchen.'),
    row('Laktosefreie Milch', '1 l', 'seit Mo'),
    row('Mascarpone', '250 g', 'seit Mo')])}
${group('Konserven und Vorrat', [
    row('Thunfisch (Dose)', '1 Dose', 'offen seit gestern', 'Offene Fischdose: am selben Tag verbrauchen, Rest nicht aufheben.'),
    row('Reis', '500 g', 'seit Mo'),
    row('Olivenöl', '', 'seit 3 Wochen')])}
${group('Gemüse und Obst', [
    row('Karotten', '4', 'seit Mo'),
    row('Zucchini', '2', 'seit Mo'),
    row('Zwiebeln', '', 'seit 2 Wochen')])}
</div>
<p class="hint pantry-note">Hinweise zu offenen Sachen kommen aus Lagerregeln mit Quelle. Sie ändern nie die Ampel.</p>`);
}

if (state === 'cooked') {
  const check = (name, text, checked) => `
<li class="pantry-used">
  <label class="pantry-used__row">
    <input type="checkbox" class="pantry-used__box" ${checked ? 'checked' : ''} />
    <span class="pantry-used__body"><span class="pantry-used__name">${name}</span><span class="pantry-used__text">${text}</span></span>
  </label>
</li>`;
  document.body.insertAdjacentHTML('beforeend', `
<div popover="manual" class="sheet" id="mock-used" role="dialog" aria-labelledby="mock-used-title">
  <div class="sheet__head"><h2 id="mock-used-title" class="sheet__title">Was ist aufgebraucht?</h2></div>
  <p class="hint">Hähnchen mit Reis, 2 Portionen. Abgezogen, wo die Menge klar ist. Haken heisst: ganz aufgebraucht.</p>
  <ul class="list pantry-used__list">
    ${check('Reis', '300 g abgezogen, 200 g bleiben', false)}
    ${check('Karotten', '2 abgezogen, 2 bleiben', false)}
    ${check('Olivenöl', 'Menge unklar: leer?', false)}
    ${check('Zwiebeln', 'Aufgebraucht', true)}
  </ul>
  <div class="pantry-used__actions">
    <button type="button" class="btn btn--primary">Speichern</button>
    <button type="button" class="btn btn--quiet">Nichts ändern</button>
  </div>
</div>`);
  document.getElementById('mock-used').showPopover();
}

const st = document.createElement('style');
st.textContent = `
.pantry-switch{margin-block:var(--space-2) var(--space-4)}
.pantry-putaway{display:grid;gap:var(--space-2);justify-items:start;padding-top:var(--space-3)}
.pantry-putaway .hint{margin:0}
.pantry-item{display:flex;align-items:center;gap:var(--space-3)}
.pantry-item .shop-item__body{flex:1}
.pantry-item__hint{display:flex;gap:var(--space-1);align-items:flex-start;color:var(--color-text-2);font-size:var(--text-sm);margin-top:var(--space-1)}
.pantry-item__hint .icon{width:16px;height:16px;flex:none;margin-top:2px}
.pantry-item__meta{display:block;color:var(--color-text-2);font-size:var(--text-sm)}
.pantry-item__chevron{color:var(--color-text-2);flex:none;display:flex}
.pantry-cook{margin-block:var(--space-3) var(--space-4)}
.pantry-note{margin-top:var(--space-4)}
.pantry-used__list{list-style:none;margin:var(--space-3) 0;padding:0}
.pantry-used__row{display:flex;gap:var(--space-3);align-items:flex-start;min-height:44px;padding:var(--space-2) 0;border-bottom:1px solid var(--color-line)}
.pantry-used__box{width:22px;height:22px;margin-top:2px;accent-color:var(--color-accent)}
.pantry-used__body{display:grid}
.pantry-used__name{font-weight:var(--weight-semibold, 600)}
.pantry-used__text{color:var(--color-text-2);font-size:var(--text-sm)}
.pantry-used__actions{display:flex;gap:var(--space-2);flex-wrap:wrap}
`;
document.head.append(st);
})();
