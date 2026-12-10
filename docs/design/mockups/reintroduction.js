// Mock-up of the guided reintroduction (docs/plans/reintroduction.md). Not shipped code: it
// rewrites the live diary page in the browser so the mock-up uses the real tokens and components.
// Render: start the app with demo data (skill check-ui), open /tagebuch at 390 px, set
// `window.MOCK_STATE` and evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light
// and dark. The UI texts are German on purpose: they are draft wording for the locale files,
// not code strings.
//   start   the "Nächsten Test starten" sheet: group, food and the three day amounts
//   day     a running lactose test on day 2, day 1 eaten without complaints
//   check   day 2 eaten, the day check "Wie ging's nach dem Test?"
//   pause   after day 3, the pause with its end date and the result choice open
//   result  the result block after an early stop on day 3: suggestion and choices
(() => {
const state = window.MOCK_STATE ?? 'day';
const check = '<svg class="icon" viewBox="0 0 24 24" width="16" height="16" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M5 12l4 4 10-10"></path></svg>';

// Day strip: one cell per test day and the pause. kind: done-ok | done-mild | done-strong | today | open | planned | pause
const cell = (label, amount, kind, note) => `
<li class="test-strip__day test-strip__day--${kind}" ${kind === 'today' ? 'aria-current="step"' : ''}>
  <span class="test-strip__label">${label}</span>
  <span class="test-strip__amount">${amount}</span>
  <span class="test-strip__state">${kind.startsWith('done-ok') ? check : ''}${note}</span>
</li>`;

const strip = cells => `<ol class="test-strip" aria-label="Testverlauf">${cells.join('')}</ol>`;

const head = (day) => `
<h2 class="diary-phase__title">Low FODMAP: Testphase <span class="diary-phase__day">Tag 23</span></h2>
<div class="test-card">
  <p class="test-card__what"><strong>Test: Laktose</strong> mit Milch${day ? ` · <span class="test-card__day">${day}</span>` : ''}</p>`;

const footer = `<p class="hint">Ein Vorschlag aus Ernährungsleitfäden. Teste am besten mit deiner Ernährungsberatung.</p>`;

const cards = {
  day: `${head('Testtag 2 von 3')}
  ${strip([
    cell('Tag 1', '125 g', 'done-ok', 'ohne'),
    cell('Tag 2', '250 g', 'today', 'heute'),
    cell('Tag 3', '375 g', 'planned', ''),
    cell('Pause', '3 Tage', 'pause', ''),
  ])}
  <p class="test-card__task">Heute: <strong>250 g Milch</strong> (etwa ein grosses Glas), am besten zur gleichen Zeit wie gestern.</p>
  <div class="test-card__actions">
    <button type="button" class="btn btn--primary">Gegessen</button>
    <a href="#" class="btn btn--quiet">Anderes eingetragen</a>
  </div>
  ${footer}
</div>`,
  check: `${head('Testtag 2 von 3')}
  ${strip([
    cell('Tag 1', '125 g', 'done-ok', 'ohne'),
    cell('Tag 2', '250 g', 'open', 'offen'),
    cell('Tag 3', '375 g', 'planned', ''),
    cell('Pause', '3 Tage', 'pause', ''),
  ])}
  <p class="test-card__task">Gegessen um 12:30. <strong>Wie ging's nach dem Test?</strong></p>
  <div class="test-card__actions">
    <button type="button" class="btn btn--primary">Ohne Beschwerden</button>
    <button type="button" class="btn btn--secondary">Beschwerden eintragen</button>
  </div>
  <p class="hint">Morgen geht es mit 375 g weiter, sobald du das eingetragen hast. Bei starken Beschwerden: hör mit dem Test auf und sprich mit deiner Ärztin oder deinem Arzt.</p>
</div>`,
  pause: `${head('')}
  ${strip([
    cell('Tag 1', '125 g', 'done-ok', 'ohne'),
    cell('Tag 2', '250 g', 'done-ok', 'ohne'),
    cell('Tag 3', '375 g', 'done-mild', 'leicht'),
    cell('Pause', 'bis Sa', 'today', 'läuft'),
  ])}
  <p class="test-card__task"><strong>Pause bis Samstag, 14. Dezember.</strong> Iss wieder wie in der Karenzphase. Danach kannst du die nächste Gruppe testen.</p>
  <div class="test-card__actions">
    <button type="button" class="btn btn--primary">Ergebnis wählen</button>
    <button type="button" class="btn btn--secondary" aria-disabled="true">Nächsten Test starten</button>
  </div>
  ${footer}
</div>`,
  result: `${head('')}
  ${strip([
    cell('Tag 1', '125 g', 'done-ok', 'ohne'),
    cell('Tag 2', '250 g', 'done-mild', 'leicht'),
    cell('Tag 3', '375 g', 'done-strong', 'mittel'),
    cell('Pause', 'bis Sa', 'today', 'läuft'),
  ])}
  <p class="test-card__task">Bis 250 g ging es gut, nach 375 g kamen mittlere Beschwerden. Was soll für dich zählen?</p>
  <fieldset class="field test-result">
    <legend class="visually-hidden">Ergebnis für Milch</legend>
    <label class="test-result__choice test-result__choice--suggested"><input type="radio" name="r" checked class="test-result__radio"/>
      <span><strong>Milch bis 250 g pro Portion ist okay</strong><span class="test-result__tag">Vorschlag</span><span class="hint">Rezepte mit mehr Milch bleiben für dich gelb oder rot.</span></span></label>
    <label class="test-result__choice"><input type="radio" name="r" class="test-result__radio"/>
      <span><strong>Wenig Laktose ist okay</strong><span class="hint">Hartkäse und Butter zählen dann als passend.</span></span></label>
    <label class="test-result__choice"><input type="radio" name="r" class="test-result__radio"/>
      <span><strong>Laktose weiter meiden</strong></span></label>
    <label class="test-result__choice"><input type="radio" name="r" class="test-result__radio"/>
      <span><strong>Später nochmal testen</strong><span class="hint">Nichts ändert sich.</span></span></label>
  </fieldset>
  <div class="test-card__actions"><button type="button" class="btn btn--primary btn--block">Speichern</button></div>
  ${footer}
</div>`,
};

const sheet = `
<div class="sheet test-sheet" role="dialog" aria-labelledby="mock-sheet-title">
  <div class="sheet__head">
    <h2 id="mock-sheet-title" class="sheet__title">Nächsten Test starten</h2>
    <button type="button" class="btn btn--quiet">Abbrechen</button>
  </div>
  <fieldset class="field">
    <legend class="field__label">Welche Gruppe?</legend>
    <div class="chip-choices">
      <label class="chip"><input type="radio" name="g" class="visually-hidden" checked/>Laktose</label>
      <label class="chip">Fruktose</label><label class="chip">Sorbit</label>
      <label class="chip">Mannit</label><label class="chip">GOS</label><label class="chip">Fruktane</label>
    </div>
    <p class="hint">Laktose zuerst: Verträgst du sie, darfst du in den nächsten Tests wieder Milchprodukte essen.</p>
  </fieldset>
  <fieldset class="field">
    <legend class="field__label">Womit?</legend>
    <div class="chip-choices">
      <label class="chip"><input type="radio" name="f" class="visually-hidden" checked/>Milch</label>
      <label class="chip">Joghurt</label><label class="chip">Anderes …</label>
    </div>
  </fieldset>
  <fieldset class="field test-sheet__amounts">
    <legend class="field__label">Wie viel pro Tag?</legend>
    ${[['Tag 1', 125], ['Tag 2', 250], ['Tag 3', 375]].map(([d, g]) => `
    <div class="test-sheet__amount"><span>${d}</span>
      <div class="stepper" role="group" aria-label="Menge ${d}">
        <button type="button" class="stepper__btn" aria-label="Weniger">−</button>
        <input type="number" class="stepper__value stepper__input" value="${g}" inputmode="numeric"/>
        <span class="upto__unit" aria-hidden="true">g</span>
        <button type="button" class="stepper__btn" aria-label="Mehr">+</button>
      </div></div>`).join('')}
    <p class="hint">Bei Getränken ungefähr ml. Ein Vorschlag aus Ernährungsleitfäden: Passe die Mengen mit deiner Ernährungsberatung an.</p>
  </fieldset>
  <div class="sheet__actions test-card__actions">
    <button type="button" class="btn btn--primary">Heute starten</button>
    <button type="button" class="btn btn--secondary">Morgen starten</button>
  </div>
</div>`;

const card = `<section class="diary-phase diary-phase--active" data-mock-test>${cards[state === 'start' ? 'pause' : state]}</section>`;
const old = document.querySelector('.diary-phase');
if (old) old.outerHTML = card;
else document.querySelector('.diary__actions').insertAdjacentHTML('afterend', card);
document.querySelector('[data-mock-test]').scrollIntoView({ block: 'start' });
window.scrollBy(0, -80);
if (state === 'start') {
  document.body.insertAdjacentHTML('beforeend', `<div class="mock-backdrop"></div>${sheet}`);
}

const st = document.createElement('style');
st.textContent = `
.test-card{display:grid;gap:var(--space-3)}
.test-card__what{margin:0}
.test-card__day{color:var(--color-text-2)}
.test-card__task{margin:0}
.test-card__actions{display:flex;flex-wrap:wrap;gap:var(--space-2);align-items:center}
.test-strip{list-style:none;margin:0;padding:0;display:grid;grid-template-columns:repeat(4,1fr);gap:var(--space-2)}
.test-strip__day{display:grid;gap:2px;padding:var(--space-2);border-radius:var(--radius-inner, 10px);background:var(--color-surface-2);font-size:var(--text-sm);min-height:44px}
.test-strip__label{font-weight:var(--weight-semibold, 600)}
.test-strip__amount{color:var(--color-text-2)}
.test-strip__state{display:flex;align-items:center;gap:2px;font-size:var(--text-xs, .75rem);color:var(--color-text-2)}
.test-strip__day--done-ok .test-strip__state{color:var(--color-ok)}
.test-strip__day--done-mild .test-strip__state{color:var(--color-warn)}
.test-strip__day--done-strong{background:var(--color-warn-bg)}
.test-strip__day--done-strong .test-strip__state{color:var(--color-warn)}
.test-strip__day--today{outline:2px solid var(--color-accent);outline-offset:-2px;background:var(--color-accent-soft)}
.test-strip__day--open .test-strip__state{color:var(--color-warn)}
.test-strip__day--pause{background:transparent;border:1px dashed var(--color-line)}
.test-result{display:grid;gap:var(--space-2);border:0;padding:0;margin:0}
.test-result__choice{display:grid;grid-template-columns:auto 1fr;gap:var(--space-2);align-items:start;padding:var(--space-3);border:1px solid var(--color-line);border-radius:var(--radius-inner, 10px);min-height:44px}
.test-result__choice > span{display:grid;gap:2px}
.test-result__choice--suggested{border-color:var(--color-accent)}
.test-result__radio{margin-top:3px;accent-color:var(--color-accent)}
.test-result__tag{justify-self:start;font-size:var(--text-xs, .75rem);padding:0 var(--space-2);border-radius:var(--radius-pill);background:var(--color-accent-soft);color:var(--color-text)}
.mock-backdrop{position:fixed;inset:0;background:rgb(0 0 0 / .35);z-index:50}
.test-sheet{position:fixed;left:0;right:0;bottom:0;max-height:88vh;overflow:auto;z-index:51;display:grid;gap:var(--space-3);margin:0;inset:auto 0 0 0}
.test-sheet__amounts{display:grid;gap:var(--space-2)}
.test-sheet__amount{display:flex;justify-content:space-between;align-items:center;gap:var(--space-3)}
`;
document.head.append(st);
})();
