// Mock-up of the restaurant memory (docs/plans/restaurant-memory.md, plan docs/plans/restaurant-memory.md).
// Not shipped code: it rewrites the live "Auswärts essen" menu page in the browser so the
// mock-up uses the real tokens and components. Render: start the app with demo data (skill
// check-ui), open /auswaerts/speisekarte at 390 px, set `window.MOCK_STATE` and evaluate this
// file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are German
// on purpose: draft wording for the locale files. Restaurants, people and dishes are made up.
//   list     the third segment "Restaurants" with two restaurants
//   detail   one restaurant for the party: not tolerated first, an open answer, new visit
//   menu     a dish row of a linked menu with the quiet "Letztes Mal" line
(() => {
const state = window.MOCK_STATE ?? 'list';
// Live icons (Icon.razor), copied so the mock-up needs no server change.
const svg = (d) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
const icons = {
  check: svg('<path d="m5 12.5 4.5 4.5L19 7.5"/>'),
  x: svg('<path d="M18 6 6 18"/><path d="m6 6 12 12"/>'),
  plus: svg('<path d="M12 5v14"/><path d="M5 12h14"/>'),
  chevron: svg('<path d="m9 6 6 6-6 6"/>'),
  signpost: svg('<path d="M12 3v18"/><path d="M5 6h11l3 2.5L16 11H5z"/><path d="M19 14H8l-3 2.5L8 19h11"/>'),
};
const ok = `<span class="tried__state tried__state--ok">${icons.check}Vertragen</span>`;
const no = `<span class="tried__state tried__state--no">${icons.x}Nicht vertragen</span>`;

document.head.insertAdjacentHTML('beforeend', `
<style id="mock-restaurants">
  .rest-orders { display: grid; gap: var(--space-4); margin: 0; padding: 0; list-style: none; }
  .rest-person__name { margin: 0 0 var(--space-2); font-weight: 600; }
  .rest-order { display: grid; gap: var(--space-1); padding: var(--space-2) 0; border-top: 1px solid var(--color-border); }
  .rest-order__dish { margin: 0; }
  .rest-order__meta { display: flex; flex-wrap: wrap; gap: var(--space-2); align-items: center; color: var(--color-text-2); font-size: var(--text-sm); }
  .rest-order__ask { display: flex; gap: var(--space-2); }
  .rest-route { display: inline-flex; gap: var(--space-1); align-items: center; }
  .rest-foot { color: var(--color-text-2); font-size: var(--text-sm); }
</style>`);

// Third segment, as EatingOutTabs would render it.
const tabs = document.querySelector('.eat__tabs');
tabs?.querySelectorAll('[aria-current]').forEach((a) => a.removeAttribute('aria-current'));
tabs?.insertAdjacentHTML('beforeend', '<a href="#" class="segmented__item">Restaurants</a>');
if (state !== 'menu') tabs?.lastElementChild?.setAttribute('aria-current', 'page');
else tabs?.children[1]?.setAttribute('aria-current', 'page');

const audience = document.querySelector('.audience');
// Drop everything after the "Today for" picker; the mock-up fills in its own content.
while (audience?.nextElementSibling) audience.nextElementSibling.remove();
const sub = document.querySelector('.page-subtitle');

if (state === 'list') {
  sub.textContent = 'Was ihr wo gegessen habt und wie es euch bekommen ist.';
  audience.insertAdjacentHTML('afterend', `
  <div class="actions"><button type="button" class="btn btn--secondary">${icons.plus}Restaurant hinzufügen</button></div>
  <ul class="list">
    <li><a href="#" class="row"><span class="row__thumb row__thumb--empty" aria-hidden="true">D</span>
      <span class="row__body"><span class="row__title">Da Mario</span>
      <span class="row__meta"><span>Zürich, Langstrasse · zuletzt am 28. Nov.</span><span class="tried__state tried__state--no">${icons.x}1 nicht vertragen</span></span></span>${icons.chevron}</a></li>
    <li><a href="#" class="row"><span class="row__thumb row__thumb--empty" aria-hidden="true">S</span>
      <span class="row__body"><span class="row__title">Sushi Yoko</span>
      <span class="row__meta"><span>Bern · zuletzt am 12. Okt.</span><span class="tried__state tried__state--ok">${icons.check}2 von 2 vertragen</span></span></span>${icons.chevron}</a></li>
  </ul>
  <p class="rest-foot">Nur für euren Haushalt. Kein Urteil über das Restaurant.</p>`);
} else if (state === 'detail') {
  // One level below the list: back to "Restaurants", no segmented control.
  tabs?.remove();
  const back = document.querySelector('.back-link');
  back.lastChild.textContent = 'Restaurants';
  document.querySelector('.page-title').textContent = 'Da Mario';
  sub.innerHTML = `Zürich, Langstrasse · <a href="#" class="rest-route">${icons.signpost}Route</a>`;
  audience.insertAdjacentHTML('afterend', `
  <div class="actions"><button type="button" class="btn btn--primary">${icons.plus}Neuer Besuch</button></div>
  <section class="section" aria-labelledby="rest-for">
    <h2 id="rest-for" class="section__title">Für Mia und Ben</h2>
    <ul class="rest-orders">
      <li><p class="rest-person__name">Mia</p>
        <div class="rest-order"><p class="rest-order__dish" lang="it">Zuppa di pesce</p>
          <p class="rest-order__meta">${no}<span>28. Nov.</span><span>„Bauchweh am Abend“</span></p></div>
        <div class="rest-order"><p class="rest-order__dish" lang="it">Risotto alla zucca</p>
          <p class="rest-order__meta">${ok}<span>3. Okt.</span></p></div></li>
      <li><p class="rest-person__name">Ben</p>
        <div class="rest-order"><p class="rest-order__dish">Pizza Margherita</p>
          <p class="rest-order__meta"><span>Vertragen?</span><span>28. Nov.</span></p>
          <div class="rest-order__ask chip-choices"><button type="button" class="chip">${icons.check}Vertragen</button><button type="button" class="chip">${icons.x}Nicht vertragen</button></div></div></li>
    </ul>
  </section>
  <ul class="list"><li><a href="#" class="row"><span class="row__body"><span class="row__title">Speisekarte vom 28. Nov.</span></span>${icons.chevron}</a></li></ul>
  <p class="rest-foot">Nur für euren Haushalt. Kein Urteil über das Restaurant.</p>`);
} else {
  audience.insertAdjacentHTML('afterend', `
  <section class="section" aria-labelledby="menu-dishes">
    <h2 id="menu-dishes" class="section__title">Da Mario, Speisekarte vom 28. Nov.</h2>
    <ul class="list menu-dishes">
      <li class="row menu-dish"><div class="menu-dish__head">
        <span class="menu-dish__name" lang="it">Zuppa di pesce</span>
        <span class="verdict verdict--stop"><span class="verdict__dot" aria-hidden="true"></span>Eher nicht</span>
        <span class="menu-dish__line hint">wahrscheinlich Fisch, nicht ganz frisch</span>
        <span class="menu-dish__line hint">Letztes Mal: Mia nicht vertragen</span></div></li>
      <li class="row menu-dish"><div class="menu-dish__head">
        <span class="menu-dish__name" lang="it">Risotto alla zucca</span>
        <span class="verdict verdict--warn"><span class="verdict__dot" aria-hidden="true"></span>Nachfragen</span>
        <span class="menu-dish__line hint">Parmesan? Brühe?</span>
        <span class="menu-dish__line hint">Letztes Mal: Mia vertragen</span></div></li>
    </ul>
  </section>`);
}
})();
