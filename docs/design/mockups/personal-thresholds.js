// Mock-up of personal thresholds (ADR 0035, plan
// docs/plans/auto-2026-12-08-thresholds-design.md). Not shipped code: it rewrites the live
// diary and person pages in the browser so the mock-up uses the real tokens and components.
// Render: start the app with demo data (skill check-ui), open /tagebuch or
// /profile/person/standard at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g.
// with Playwright `page.evaluate(...)`, in light and dark. The UI texts are German on
// purpose: they are draft wording for the locale files, not code strings.
//   offer    /tagebuch: the "Vorschlag" block with a trait and an ingredient offer
//   saved    /tagebuch: after "Ja, zählen" on the ingredient offer, with "Rückgängig"
//   person   /profile/person/standard: "Verträgt trotzdem" chip with an amount
(() => {
const state = window.MOCK_STATE ?? 'offer';
const x = '<svg class="icon chip-input__x" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="M6 6l12 12M18 6 6 18"></path></svg>';

const offer = (name, count, question) => `
<li class="threshold-offer">
  <div class="diary-hint"><span class="diary-hint__name">${name}</span><span class="diary-hint__count">${count}</span></div>
  <p class="threshold-offer__question">${question}</p>
  <div class="threshold-offer__actions">
    <button type="button" class="btn btn--primary">Ja, zählen</button>
    <button type="button" class="btn btn--secondary">Nicht jetzt</button>
  </div>
</li>`;

const saved = `
<li class="threshold-offer threshold-offer--saved" role="status">
  <p class="threshold-offer__question">Gespeichert: Parmesan bis 10 g pro Portion zählt für dich als okay. Ändern kannst du das jederzeit unter Personen.</p>
  <div class="threshold-offer__actions"><button type="button" class="btn btn--secondary">Rückgängig</button></div>
</li>`;

const block = `
<div class="threshold-offers">
  <h3 class="diary-hints__title">Vorschlag</h3>
  <ul class="threshold-offers__list">
    ${offer('Fruktose', '5-mal, nie Beschwerden', 'Deine Notizen zeigen: wenig Fruktose pro Portion ging gut. Wenig davon als okay zählen?')}
    ${state === 'saved' ? saved : offer('Parmesan', '6-mal, nie Beschwerden', 'Deine Notizen zeigen: bis 10 g pro Portion ging gut. So viel als okay zählen?')}
  </ul>
  <p class="hint">Gezählt aus den letzten 90 Tagen. Teste deine Schwelle vorsichtig und sprich mit Ärztin, Arzt oder Ernährungsberatung.</p>
</div>`;

const hints = `
<section class="diary-hints" aria-labelledby="mock-hints-title">
  <h2 id="mock-hints-title" class="section__title">Hinweise</h2>
  ${block}
  <p class="diary-hints__base">3 von 24 Mahlzeiten hatten danach Beschwerden.</p>
  <details class="diary-hints__more"><summary class="diary-hints__summary">Mehr anzeigen</summary></details>
</section>`;

if (state === 'person') {
  const own = [...document.querySelectorAll('fieldset.group__set')].find(f => f.querySelector('legend')?.textContent.includes('Eigene'));
  const chips = own.querySelector('[data-chip-input-chips]');
  const chip = (word, meta) => `<label class="chip chip-input__chip"><input type="checkbox" name="tolerated" value="${word}" checked class="visually-hidden"/><span>${word}${meta ? `<span class="chip__meta"> · ${meta}</span>` : ''}</span>${x}</label>`;
  chips.innerHTML = chip('Parmesan', 'bis 10 g') + chip('Spinat', '');
  own.scrollIntoView({ block: 'center' });
} else {
  const existing = document.querySelector('.diary-hints');
  if (existing) existing.outerHTML = hints;
  else document.querySelector('.diary__actions').insertAdjacentHTML('afterend', hints);
  document.querySelector('.threshold-offers').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -120);
}

const st = document.createElement('style');
st.textContent = `
.threshold-offers{display:grid;gap:var(--space-2)}
.threshold-offers__list{list-style:none;display:grid;gap:var(--space-3);margin:0;padding:0}
.threshold-offer{display:grid;gap:var(--space-2);padding:var(--space-3) 0;border-bottom:1px solid var(--color-line)}
.threshold-offer__question{font-size:var(--text-sm);margin:0}
.threshold-offer__actions{display:flex;flex-wrap:wrap;gap:var(--space-2)}
.threshold-offer--saved .threshold-offer__question{color:var(--color-text-2)}
.chip__meta{color:var(--color-text-2);font-weight:var(--weight-regular, 400)}
`;
document.head.append(st);
})();
