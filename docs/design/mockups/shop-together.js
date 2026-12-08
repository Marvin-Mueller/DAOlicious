// Mock-up of shopping together, live (docs/plans/shopping-together.md, plan docs/plans/shopping-together.md).
// Not shipped code: it rewrites the live shopping list in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), put the
// demo recipes on the list, open `/einkauf` at 390 px, set `window.MOCK_STATE` and evaluate
// this file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are
// German on purpose: they are draft wording for the locale files, not code strings. Names and
// markets are made up.
//   start   trip card with "Gemeinsam einkaufen" (a market is chosen, nobody shares yet)
//   sheet   who shops along and the suggested split by department, each part one tap to swap
//   mine    this device's part only ("Nur meinen Teil"), the partner's progress in the trip card
//   all     the whole list, other parts marked with their person, a line ticked by Tom
(() => {
const state = window.MOCK_STATE ?? 'mine';
const style = `
<style id="mock-together">
  .together { display: grid; gap: var(--space-2); margin-top: var(--space-2); padding-top: var(--space-2); border-top: 1px solid var(--color-line); }
  .together__status { margin: 0; font-size: var(--text-sm); color: var(--color-text-2); }
  .together__people { display: grid; gap: var(--space-1); margin: 0; padding: 0; list-style: none; font-size: var(--text-sm); }
  .together__person { display: flex; justify-content: space-between; gap: var(--space-2); }
  .trip-market .chip[aria-pressed="true"] { background: var(--color-surface); border-color: var(--color-accent); }
  .together__count { color: var(--color-text-2); font-variant-numeric: tabular-nums; }
  .together__actions { display: flex; flex-wrap: wrap; gap: var(--space-2); align-items: center; justify-content: space-between; }
  .shop-group__owner { font-weight: 400; color: var(--color-text-2); }
  .shop-group--other .shop-item__name { color: var(--color-text-2); }
  .trip-market .btn--secondary { background: var(--color-surface); }
  .shop-item__body { flex-wrap: wrap; }
  .shop-item__by { flex-basis: 100%; font-size: var(--text-sm); color: var(--color-text-2); }
  .split { display: grid; gap: var(--space-3); }
  .split__who { display: flex; flex-wrap: wrap; gap: var(--space-2); }
  .split__part { display: grid; gap: var(--space-1); }
  .split__name { margin: 0; font-size: var(--text-sm); font-weight: 600; }
  .split__depts { display: flex; flex-wrap: wrap; gap: var(--space-2); }
  .split__lead { margin: 0; font-size: var(--text-sm); color: var(--color-text-2); }
  .trip-market__line { margin: 0; font-size: var(--text-sm); color: var(--color-text-2); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

const parts = { Lena: ['produce', 'meat-fish'], Tom: ['dairy', 'pantry', 'spices'] };
const ownerOf = dept => Object.keys(parts).find(p => parts[p].includes(dept));

const together = {
  start: `<div class="together"><div class="together__actions">
    <p class="together__status">Zu zweit schneller: teilt die Liste nach Abteilungen auf.</p>
    <button type="button" class="btn btn--secondary btn--sm">Gemeinsam einkaufen</button></div></div>`,
  sheet: `<div class="together"><div class="together__actions">
    <p class="together__status">Zu zweit schneller: teilt die Liste nach Abteilungen auf.</p>
    <button type="button" class="btn btn--secondary btn--sm">Gemeinsam einkaufen</button></div></div>`,
  live: `<div class="together">
    <p class="together__status">Gemeinsam mit Tom, live</p>
    <ul class="together__people">
      <li class="together__person"><span>Du: Obst &amp; Gemüse, Fleisch &amp; Fisch</span><span class="together__count">4 offen</span></li>
      <li class="together__person"><span>Tom: Milchprodukte, Vorrat, Gewürze</span><span class="together__count">6 von 8 offen</span></li>
    </ul>
    <div class="together__actions">
      <button type="button" class="chip" aria-pressed="${state === 'mine'}">Nur meinen Teil</button>
      <button type="button" class="btn btn--quiet btn--sm">Beenden</button>
    </div></div>`,
};

const trip = `
<section class="trip-market" aria-labelledby="trip-market-heading">
  <h2 id="trip-market-heading" class="trip-market__title">Hier kaufst du ein</h2>
  <p class="trip-market__line"><strong>Migros Limmatplatz</strong> · offen bis 20:00 · 350 m</p>
  ${state === 'mine' || state === 'all' ? together.live : together[state]}
</section>`;
document.querySelector('.trip-market')?.remove();
// The demo household has no favourite markets: hide "Wo kaufst du ein?", the card stands in for a chosen one.
document.querySelector('[aria-labelledby="shop-markets-heading"]')?.remove();
const groups = document.querySelector('.shop-groups');
groups.insertAdjacentHTML('beforebegin', trip);

// The department sections: their key is in the heading id (shop-dept-<key>).
for (const section of groups.querySelectorAll('.shop-group')) {
  const dept = section.querySelector('.shop-group__title').id.replace('shop-dept-', '');
  const owner = ownerOf(dept);
  if (state === 'mine' && owner !== 'Lena') section.remove();
  if (state === 'all' && owner === 'Tom') {
    section.classList.add('shop-group--other');
    section.querySelector('.shop-group__title').insertAdjacentHTML('beforeend', ' <span class="shop-group__owner">· Tom</span>');
  }
}
if (state === 'all') {
  const gouda = [...groups.querySelectorAll('.shop-item')].find(b => b.textContent.includes('Gouda'));
  if (gouda) {
    gouda.setAttribute('aria-pressed', 'true');
    gouda.classList.add('shop-item--done');
    gouda.querySelector('.shop-item__body').insertAdjacentHTML('beforeend', '<span class="shop-item__by">Tom hat es</span>');
  }
}

if (state === 'sheet') {
  const chip = (label, on) => `<button type="button" class="chip" aria-pressed="${on}">${label}</button>`;
  const deptName = { produce: 'Obst & Gemüse', 'meat-fish': 'Fleisch & Fisch', dairy: 'Milchprodukte', pantry: 'Vorrat', spices: 'Gewürze' };
  const part = (who, label) => `<div class="split__part"><p class="split__name">${label}</p>
    <div class="split__depts">${parts[who].map(d => chip(deptName[d], true)).join('')}</div></div>`;
  document.body.insertAdjacentHTML('beforeend', `
<div id="together" popover class="sheet" aria-labelledby="together-title">
  <div class="sheet__head">
    <h2 id="together-title" class="sheet__title">Gemeinsam einkaufen</h2>
    <button type="button" class="btn btn--quiet" popovertarget="together" popovertargetaction="hide">Abbrechen</button>
  </div>
  <div class="split">
    <div class="split__who" role="group" aria-label="Wer kauft mit?">${chip('Lena (du)', true)}${chip('Tom', true)}${chip('Mia', false)}</div>
    <p class="split__lead">Jede Person nimmt einen Teil des Ladens, in eurer Laufrichtung. Tippe eine Abteilung an, um sie zu tauschen.</p>
    ${part('Lena', 'Du · 4 Sachen')}
    ${part('Tom', 'Tom · 8 Sachen')}
    <button type="button" class="btn btn--primary">Los geht's</button>
  </div>
</div>`);
  document.getElementById('together').showPopover();
}
window.scrollTo(0, 0);
})();
