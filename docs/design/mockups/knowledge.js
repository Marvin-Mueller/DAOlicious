// Mock-up of the knowledge articles (ADR 0041, plan
// docs/plans/auto-2026-12-08-knowledge-design.md). Not shipped code: it rewrites the live
// recipe page and help page in the browser so the mock-up uses the real tokens and
// components. Render: start the app with demo data (skill check-ui), open the page at 390 px,
// set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright `page.evaluate(...)`,
// in light and dark. The UI and article texts are German on purpose: they are draft wording
// for 23b, not code strings, and the article text is a placeholder until its sources are
// checked.
//   panel    /recipe/yellow-pasta-cremefraiche: "Mehr dazu" line under the reasons
//   article  /recipe/yellow-pasta-cremefraiche: the page is replaced by the article page
//            /wissen/histamine-in-food as it would render
//   help     /hilfe: section "Gut zu wissen" between tours and common questions
(() => {
const state = window.MOCK_STATE ?? 'panel';
const icon = (paths, cls = '') => `<svg class="icon ${cls}" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const info = icon('<circle cx="12" cy="12" r="9"></circle><path d="M12 11v5"></path><path d="M12 7.75v.01"></path>');
const chevronRight = icon('<path d="m9 6 6 6-6 6"></path>', 'row__chevron');
const chevronLeft = icon('<path d="m15 6-6 6 6 6"></path>');
const style = `
<style id="mock-knowledge">
  .verdict-panel__more { margin-top: var(--space-2); font-size: var(--text-sm); color: var(--color-text-2); display: flex; flex-wrap: wrap; align-items: center; column-gap: var(--space-3); row-gap: 0; }
  .verdict-panel__more a { display: inline-flex; align-items: center; min-height: var(--tap-min); color: var(--color-text); text-decoration: underline; text-underline-offset: 0.2em; }
  .article { max-width: 36rem; }
  .article__back { display: inline-flex; align-items: center; gap: var(--space-1); min-height: var(--tap-min); color: var(--color-text-2); }
  .article__back .icon { width: 1.1rem; height: 1.1rem; }
  .article__body p, .article__body ul { margin-top: var(--space-3); line-height: var(--leading-body); }
  .article__body ul { padding-inline-start: var(--space-5); }
  .article__disclaimer { margin-top: var(--space-6); font-size: var(--text-sm); color: var(--color-text-2); }
  .article__sources { margin-top: var(--space-8); padding-top: var(--space-4); border-top: 1px solid var(--color-line); font-size: var(--text-sm); color: var(--color-text-2); }
  .article__sources h2 { font-size: var(--text-md); color: var(--color-text); }
  .article__sources ol { margin-top: var(--space-2); padding-inline-start: var(--space-5); }
  .article__sources li + li { margin-top: var(--space-1); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

if (state === 'panel') {
  const panel = document.querySelector('.verdict-panel');
  panel.querySelector('.verdict-panel__info').setAttribute('href', '/wissen/rating?returnUrl=/recipe/yellow-pasta-cremefraiche');
  // Crème fraîche: "contains histamine and a lot of lactose" -> two articles, order of the clauses.
  panel.querySelector('.verdict-panel__audience').insertAdjacentHTML('beforebegin', `
<p class="verdict-panel__more"><span>Mehr dazu:</span>
  <a href="/wissen/histamine-in-food?returnUrl=/recipe/yellow-pasta-cremefraiche">Histamin im Essen</a>
  <a href="/wissen/lactose?returnUrl=/recipe/yellow-pasta-cremefraiche">Laktose</a>
</p>`);
  panel.scrollIntoView({ block: 'start' });
  window.scrollBy(0, -80);
}

if (state === 'article') {
  document.title = 'Warum gereifte und fermentierte Lebensmittel? · DAOlicious';
  document.querySelector('main').innerHTML = `
<div class="narrow article">
  <a class="article__back" href="/recipe/yellow-pasta-cremefraiche">${chevronLeft}Zurück zum Rezept</a>
  <header class="page-header"><h1 class="page-title">Warum gereifte und fermentierte Lebensmittel?</h1></header>
  <div class="article__body">
    <p>Histamin entsteht, wenn Bakterien Eiweiss abbauen. Je länger ein Lebensmittel reift, gärt oder lagert, desto mehr Histamin und andere biogene Amine kann es enthalten.</p>
    <p>Darum gelten vor allem <strong>gereifter Käse, Rohwurst, Sauerkraut, Sojasauce und Wein</strong> als histaminreich, frische Milchprodukte, frisches Fleisch und die meisten Gemüse nicht.</p>
    <ul>
      <li>Frischkäse, Mozzarella und junge Käse enthalten meist wenig.</li>
      <li>Die Menge schwankt stark nach Herstellung und Lagerung, auch beim selben Produkt.</li>
    </ul>
    <p>Wie viel du verträgst, ist sehr unterschiedlich. Teste deine eigene Grenze, am besten mit ärztlicher Begleitung oder einer Ernährungsberatung.</p>
  </div>
  <p class="hint article__disclaimer">Kein medizinisches Versprechen: „Passt“ heisst laut Liste verträglich. Deine Grenze testest du selbst.</p>
  <section class="article__sources" aria-labelledby="sources-heading">
    <h2 id="sources-heading">Quellen</h2>
    <ol>
      <li>Reese I. et al.: Leitlinie zum Vorgehen bei Verdacht auf Unverträglichkeit gegenüber oral aufgenommenem Histamin. Allergo J Int, 2017.</li>
      <li>EFSA: Scientific Opinion on risk based control of biogenic amine formation in fermented foods. EFSA Journal, 2011.</li>
    </ol>
    <p>Stand: Dezember 2026</p>
  </section>
</div>`;
  window.scrollTo(0, 0);
}

if (state === 'help') {
  const tours = document.getElementById('rundgaenge');
  const row = (id, title, minutes) => `
    <li><a href="/wissen/${id}?returnUrl=/hilfe" class="row row--compact"><span class="row__body"><span class="row__title">${title}</span><span class="row__meta">${minutes} Min. Lesezeit</span></span>${chevronRight}</a></li>`;
  tours.insertAdjacentHTML('afterend', `
<section class="section" id="wissen" aria-labelledby="knowledge-heading">
  <h2 id="knowledge-heading" class="section__title">Gut zu wissen</h2>
  <ul class="list">
    ${row('rating', 'So bewerten wir', 2)}
    ${row('histamine-in-food', 'Warum gereifte und fermentierte Lebensmittel?', 1)}
    ${row('fresh-and-leftovers', 'Warum frisch, warum keine Reste?', 1)}
    ${row('dao', 'Was ist DAO?', 2)}
    ${row('small-amounts', 'Was heisst „wenig ist ok“?', 1)}
    ${row('lactose', 'Wie viel Laktose geht?', 1)}
  </ul>
</section>`);
  document.getElementById('wissen').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -70);
}
})();
