// Mock-up of occasions and holiday menus (ADR 0053, plan docs/plans/auto-2026-12-08-occasions-design.md).
// Not shipped code: it rewrites the live week plan in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), open
// `/woche` at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are
// draft wording for the locale files, not code strings. Dishes, times and names are made up.
//   block     the occasion as a block on its day, with courses and "Ablauf"
//   timeline  "Ablauf" sheet: day before, on the day, between courses, a missing time
//   create    "Anlass planen" sheet (name, serving time, slot)
(() => {
const state = window.MOCK_STATE ?? 'block';
const style = `
<style id="mock-occasions">
  .plan-upcoming { margin: var(--space-1) 0 0; font-size: var(--text-sm); color: var(--color-text-2); }
  .plan-upcoming a { color: var(--color-text); text-underline-offset: 0.2em; }
  .occasion { display: grid; gap: var(--space-2); margin-top: var(--space-2); padding: var(--space-2) var(--space-3) var(--space-3); border-radius: var(--radius-lg); background: var(--color-accent-soft); }
  .occasion__head { display: grid; gap: 2px; }
  .occasion__name { margin: 0; font-size: var(--text-md); font-weight: var(--weight-strong); }
  .occasion__time { font-size: var(--text-sm); color: var(--color-text-2); font-variant-numeric: tabular-nums; }
  .occasion__courses { margin: 0; }
  .occasion__course { display: grid; gap: 2px; padding: var(--space-2) 0; border-top: 1px solid var(--color-line); }
  .occasion__course:first-child { border-top: 0; }
  .occasion__label { font-size: var(--text-xs); color: var(--color-text-2); text-transform: none; }
  .occasion__actions { display: flex; flex-wrap: wrap; gap: var(--space-2); }
  .timeline { display: grid; gap: var(--space-3); }
  .timeline__group h3 { margin: 0 0 var(--space-1); font-size: var(--text-sm); color: var(--color-text-2); font-weight: var(--weight-medium); }
  .timeline__list { margin: 0; padding: 0; list-style: none; display: grid; gap: var(--space-2); }
  .timeline__item { display: grid; grid-template-columns: 3.5rem 1fr; gap: var(--space-2); align-items: baseline; }
  .timeline__at { font-variant-numeric: tabular-nums; font-weight: var(--weight-strong); }
  .timeline__what { display: grid; gap: 2px; }
  .timeline__note { font-size: var(--text-sm); color: var(--color-text-2); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

const verdict = (kind, text) =>
  `<span class="verdict verdict--${kind}"><span class="verdict__dot" aria-hidden="true"></span>${text}</span>`;

// Upcoming occasions under the week's dates.
document.querySelector('.page-subtitle')?.insertAdjacentHTML('afterend',
  `<p class="plan-upcoming">Anlässe: <a href="#">Weihnachten · Do 24.12.</a></p>`);

const day = document.querySelectorAll('.plan-day')[3];
day.querySelector('.plan-day__title span').textContent = 'Donnerstag';
day.querySelector('.plan-day__date').textContent = '24. Dezember';
day.querySelector('.plan-day__add').insertAdjacentHTML('beforebegin', `
<section class="occasion" aria-labelledby="occasion-1">
  <div class="occasion__head">
    <h3 id="occasion-1" class="occasion__name">Weihnachten</h3>
    <span class="occasion__time">Abendessen · 18:30 · Lena, Tom, Mia + 3</span>
  </div>
  <ul class="list occasion__courses">
    <li class="occasion__course"><span class="occasion__label">Vorspeise</span><span class="row__title">Kürbissuppe mit Ingwer</span><span class="row__meta">${verdict('ok', 'Passt')}<span class="row__time">40 Min.</span></span></li>
    <li class="occasion__course"><span class="occasion__label">Hauptgang</span><span class="row__title">Rinderbraten mit Rotkraut</span><span class="row__meta">${verdict('warn', 'Mit Anpassung')}<span class="row__time">2 Std. 30 Min.</span></span></li>
    <li class="occasion__course"><span class="occasion__label">Dessert</span><span class="row__title">Panna cotta mit Birne</span><span class="row__meta">${verdict('ok', 'Passt')}<span class="row__time">Zeit fehlt</span></span></li>
  </ul>
  <div class="occasion__actions">
    <button type="button" class="btn btn--primary" popovertarget="occasion-timeline">Ablauf</button>
    <button type="button" class="btn btn--quiet">Menü vorschlagen</button>
  </div>
</section>
<div id="occasion-timeline" popover class="sheet" aria-labelledby="occasion-timeline-title">
  <div class="sheet__head">
    <h2 id="occasion-timeline-title" class="sheet__title">Ablauf Weihnachten</h2>
    <button type="button" class="btn btn--quiet" popovertarget="occasion-timeline" popovertargetaction="hide">Fertig</button>
  </div>
  <div class="timeline">
    <div class="timeline__group">
      <h3>Zeit fehlt</h3>
      <p class="hint">Panna cotta mit Birne hat keine Zeit. <a href="#">Zeit eintragen</a>, dann kommt sie in den Ablauf.</p>
    </div>
    <div class="timeline__group">
      <h3>Am Vortag, Mittwoch 23.12.</h3>
      <ul class="timeline__list">
        <li class="timeline__item"><span class="timeline__at">abends</span><span class="timeline__what"><span>Rinderbraten: über Nacht marinieren</span><span class="timeline__note">Steht so im Rezept. Für Lena kalt im Kühlschrank und nicht länger als nötig.</span></span></li>
      </ul>
    </div>
    <div class="timeline__group">
      <h3>Am Tag</h3>
      <ul class="timeline__list">
        <li class="timeline__item"><span class="timeline__at">16:30</span><span class="timeline__what"><span>Rinderbraten beginnen</span><span class="timeline__note">2 Std. 30 Min., fertig um 19:00</span></span></li>
        <li class="timeline__item"><span class="timeline__at">17:50</span><span class="timeline__what"><span>Kürbissuppe beginnen</span><span class="timeline__note">40 Min., fertig um 18:30</span></span></li>
        <li class="timeline__item"><span class="timeline__at">18:30</span><span class="timeline__what"><span>Vorspeise servieren</span></span></li>
        <li class="timeline__item"><span class="timeline__at">19:00</span><span class="timeline__what"><span>Hauptgang servieren</span></span></li>
      </ul>
    </div>
    <p class="hint">Gekochtes wird für Lena nicht am Vortag vorbereitet (histaminarm: am selben Tag essen).</p>
  </div>
  <div class="sheet__actions"><button type="button" class="btn btn--secondary">Drucken</button></div>
</div>`);

if (state === 'create') {
  document.body.insertAdjacentHTML('beforeend', `
<div id="occasion-new" popover class="sheet" aria-labelledby="occasion-new-title">
  <div class="sheet__head">
    <h2 id="occasion-new-title" class="sheet__title">Anlass planen</h2>
    <button type="button" class="btn btn--quiet" popovertarget="occasion-new" popovertargetaction="hide">Abbrechen</button>
  </div>
  <form class="form" onsubmit="return false">
    <div class="field">
      <label for="occasion-name" class="field__label">Anlass</label>
      <input id="occasion-name" class="input" list="occasion-names" value="Weihnachten" autocomplete="off" />
      <datalist id="occasion-names"><option>Weihnachten</option><option>Geburtstag</option><option>Ostern</option><option>Brunch</option></datalist>
    </div>
    <div class="field">
      <label for="occasion-day" class="field__label">Tag</label>
      <input id="occasion-day" class="input" type="date" value="2026-12-24" />
    </div>
    <div class="field">
      <label for="occasion-time" class="field__label">Essen um</label>
      <input id="occasion-time" class="input" type="time" value="18:30" />
    </div>
    <p class="hint">Bis zu einem Jahr im Voraus. Die Gänge planst du danach wie andere Rezepte, oder du lässt dir ein Menü vorschlagen.</p>
    <div class="sheet__actions"><button type="submit" class="btn btn--primary">Anlass speichern</button></div>
  </form>
</div>`);
  document.getElementById('occasion-new').showPopover();
}
if (state === 'timeline') document.getElementById('occasion-timeline').showPopover();
if (state === 'block') { day.scrollIntoView({ block: 'start' }); window.scrollBy(0, -70); }
})();
