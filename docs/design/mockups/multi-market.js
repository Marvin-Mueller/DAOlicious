// Mock-up of one trip across several markets (docs/plans/multi-market-trip.md, plan docs/plans/multi-market-trip.md).
// Not shipped code: it rewrites the live shopping list in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data and the E2E favourite market
// (skill check-ui, `e2e/fixtures/market-favourites.json` next to the DB), put the demo recipes
// on the list, tap "Hier einkaufen", open `/einkauf` at 390 px, set `window.MOCK_STATE` and
// evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts
// are German on purpose: they are draft wording for the locale files, not code strings. The
// second market is made up.
//   trip      the trip card: the current market as today, the next stop under "Danach"
//   sections  the list in one section per market, each in its own walking order
//   sheet     the item sheet of a line with "Wo kaufen?" between product and department
(() => {
const state = window.MOCK_STATE ?? 'sections';
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-multi">
  .trip-stops { display: grid; gap: 0; margin: var(--space-2) 0 0; padding: 0; list-style: none; counter-reset: stop 1; }
  .trip-next__title { margin: var(--space-3) 0 0; font-size: var(--text-sm); color: var(--color-text-2); font-weight: 600; }
  .trip-stop { display: grid; grid-template-columns: auto 1fr auto; align-items: center; gap: var(--space-2); min-height: var(--tap-min); border-top: 1px solid var(--color-line); }
  .trip-stop::before { counter-increment: stop; content: counter(stop, decimal); display: grid; place-items: center; width: 1.5rem; height: 1.5rem; border-radius: 50%; background: var(--color-surface); font-size: var(--text-sm); font-variant-numeric: tabular-nums; }
  .trip-stop__name { font-weight: 600; }
  .trip-stop__meta { display: block; font-size: var(--text-sm); color: var(--color-text-2); font-weight: 400; }
  .market-section { margin-top: var(--space-4); }
  .market-section__head { display: flex; align-items: baseline; justify-content: space-between; gap: var(--space-2); margin: 0 0 var(--space-1); }
  .market-section__title { margin: 0; font-size: var(--text-lg); }
  .market-section__meta { font-size: var(--text-sm); color: var(--color-text-2); }
  .shop-move__where { display: flex; flex-wrap: wrap; gap: var(--space-2); margin-bottom: var(--space-2); }
  .shop-move__always { display: flex; align-items: center; gap: var(--space-2); min-height: var(--tap-min); font-size: var(--text-sm); }
</style>`);

const here = 'Quartiermarkt Demo';
const second = 'Asia Shop Langstrasse';
const away = ['Basmatireis', 'Kokosmilch'];

// Trip card: the current market stays as it is; the next stops follow under "Danach".
const card = document.querySelector('.trip-market');
if (card) {
  card.insertAdjacentHTML('beforeend', `
<h3 class="trip-next__title">Danach</h3>
<ol class="trip-stops" start="2" aria-label="Nächste Märkte deiner Runde, in dieser Reihenfolge">
  <li class="trip-stop"><span class="trip-stop__name">${second}<span class="trip-stop__meta">offen bis 19:00 · 2 offen</span></span>
    <button type="button" class="btn btn--quiet btn--sm">Jetzt hier</button></li>
</ol>`);
}

// Move two lines to the second market's section.
const rows = [...document.querySelectorAll('.shop-groups .shop-list > li')];
const moved = rows.filter(li => away.some(n => li.textContent.includes(n)));
const groups = document.querySelector('.shop-groups');
if (state !== 'trip' && groups) {
  groups.insertAdjacentHTML('beforebegin', `<div class="market-section__head"><h2 class="market-section__title">${here}</h2><span class="market-section__meta">10 offen</span></div>`);
  moved.forEach(li => li.remove());
  groups.insertAdjacentHTML('afterend', `
<section class="market-section" aria-labelledby="market-2">
  <div class="market-section__head"><h2 id="market-2" class="market-section__title">${second}</h2><span class="market-section__meta">2 offen</span></div>
  <section class="shop-group" aria-labelledby="m2-pantry"><h3 id="m2-pantry" class="shop-group__title">Vorrat</h3>
    <ul class="list shop-list"></ul></section>
</section>`);
  const list = document.querySelector('.market-section .shop-list');
  moved.forEach(li => list.append(li));
  // Empty department groups left behind disappear.
  groups.querySelectorAll('.shop-group').forEach(g => { if (!g.querySelector('li')) g.remove(); });
}

if (state === 'sheet') {
  const sheet = document.getElementById('shop-move');
  sheet.querySelector('[data-move-title]').textContent = 'Basmatireis';
  sheet.querySelector('.shop-move__label').insertAdjacentHTML('beforebegin', `
<h3 class="shop-move__label">Wo kaufen?</h3>
<div class="shop-move__where" role="group" aria-label="Wo kaufen?">
  <button type="button" class="chip" aria-pressed="false">${here}</button>
  <button type="button" class="chip" aria-pressed="true">${second}</button>
  <button type="button" class="chip" aria-pressed="false">Egal wo</button>
</div>
<label class="shop-move__always"><input type="checkbox" checked> Immer dort kaufen</label>`);
  sheet.showPopover();
}

const target = state === 'sections' ? document.querySelector('.market-section') : document.querySelector('.trip-market');
if (target) window.scrollTo(0, target.getBoundingClientRect().top + scrollY - (state === 'sections' ? 260 : 70));
})();
