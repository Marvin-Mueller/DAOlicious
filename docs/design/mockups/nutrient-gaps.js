// Mock-up of the nutrient gap block in the running phase card on /tagebuch (ADR 0063, plan
// docs/plans/auto-2026-12-08-nutrient-gaps-design.md). Not shipped code: it rewrites the live
// diary in the browser so the mock-up uses the real tokens and components. Render: start the
// app with demo data (skill check-ui), open `/tagebuch` at 390 px, start a phase (the card's
// "Low FODMAP" button), set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are draft
// wording for the locale files, not code strings.
//   gap           fibre gap with three suitable recipes
//   none-fit      gap, but no recipe of the collection brings enough of it
//   fodmap-start  the one sourced reminder line in the low FODMAP avoidance phase
(() => {
const state = window.MOCK_STATE ?? 'gap';
const card = document.querySelector('.diary-phase--active');
if (!card) { return 'no running phase: start one in the phase card first'; }
const anchor = card.querySelector('.diary-phase__actions');

const note = '<p class="hint">Gezählt sind nur Mahlzeiten mit Nährwerten. Besprich Lücken mit deiner Ärztin, deinem Arzt oder deiner Ernährungsberatung.</p>';
const head = `
  <h3 class="diary-hints__title">Ballaststoffe letzte Woche</h3>
  <p class="hint">Deine Mahlzeiten mit Nährwerten hatten im Schnitt 4 g pro Mahlzeit, vor dem Start 7 g.</p>`;
const row = (title, href, amount) => `
  <li class="diary-hint"><a class="diary-hint__name" href="${href}">${title}</a><span class="diary-hint__count">${amount}</span></li>`;

if (state === 'gap') {
  anchor.insertAdjacentHTML('beforebegin', `<div class="diary-gap">${head}
    <p class="hint">Passt zu dir und bringt mehr davon:</p>
    <ul class="diary-hints__list">
      ${row('Quinoa-Bowl mit Ofengemüse', '#', '9 g pro Portion')}
      ${row('Kartoffel-Karotten-Eintopf', '#', '7 g pro Portion')}
      ${row('Haferflocken mit Heidelbeeren', '#', '5 g pro Portion')}
    </ul>${note}</div>`);
}

if (state === 'none-fit') {
  anchor.insertAdjacentHTML('beforebegin', `<div class="diary-gap">${head}
    <p class="hint">In deiner Sammlung passt gerade kein Rezept, das viel davon hat.</p>${note}</div>`);
}

if (state === 'fodmap-start') {
  const hints = card.querySelectorAll(':scope > .hint');
  const last = hints[hints.length - 1];
  last.insertAdjacentHTML('afterend', '<p class="hint">Achte in dieser Phase auf Ballaststoffe und Calcium: Weizen, Roggen, Hülsenfrüchte und Milchprodukte fallen weg. Laktosefreie Milchprodukte zählen weiter.</p>');
}
return 'ok';
})();
