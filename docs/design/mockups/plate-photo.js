// Mock-up of the plate photo in the diary (ADR 0057, plan docs/plans/auto-2026-12-08-plate-photo-design.md).
// Not shipped code: it rewrites the live diary's meal sheet in the browser so the mock-up
// uses the real tokens and components. Render: start the app with demo data (skill
// check-ui), open `/tagebuch` at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g.
// with Playwright `page.evaluate(...)`, in light and dark. The UI texts are German on purpose:
// they are draft wording for the locale files, not code strings. Dishes are made up.
//   sheet    the meal sheet: today's planned and cooked dishes, then "Foto vom Teller"
//   reading  the same sheet while the photo is being matched
//   pick     the candidates after the match: up to three own recipes and "Keins davon"
(() => {
const state = window.MOCK_STATE ?? 'sheet';
const sheet = document.getElementById('diary-meal');
const head = sheet.querySelector('.sheet__head');
const icon = (paths) => `<svg viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const camera = icon('<path d="M4 8h3l2-3h6l2 3h3v11H4z" /><circle cx="12" cy="13" r="3.5" />');
const chips = (titles) => titles.map(t => `<button type="button" class="chip diary__planned">${t}</button>`).join('');

sheet.querySelectorAll('fieldset.field').forEach(f => { if (f.querySelector('.diary__planned')) f.remove(); });

const today = `
  <fieldset class="field">
    <legend class="field__label">Heute geplant oder gekocht</legend>
    <div class="chip-choices">${chips(['Hähnchen mit Reis', 'Ofengemüse mit Feta'])}</div>
  </fieldset>`;
const photo = `
  <div class="field">
    <label class="btn btn--secondary btn--block upload">${camera}Foto vom Teller
      <input type="file" accept="image/*" capture="environment" class="upload__input" />
    </label>
    <p class="hint">Nur den Teller fotografieren. Das Foto wird nach dem Erkennen gelöscht.</p>
  </div>`;
const reading = `
  <div class="field" aria-busy="true">
    <button type="button" class="btn btn--secondary btn--block" disabled>${camera}Foto wird erkannt …</button>
    <p class="hint" role="status">Wir vergleichen es mit euren eigenen Rezepten. Du kannst das Blatt offen lassen.</p>
  </div>`;
const pick = `
  <fieldset class="field">
    <legend class="field__label">Ist es eines davon?</legend>
    <div class="chip-choices">${chips(['Kürbisrisotto', 'Rüebli-Ingwer-Suppe', 'Polenta mit Pilzen'])}
      <button type="button" class="chip chip--quiet">Keins davon</button>
    </div>
    <p class="hint">Nur eure eigenen Rezepte. Tipp eines an, es kommt wie ein geplantes Gericht ins Tagebuch.</p>
  </fieldset>`;

const html = state === 'reading' ? today + reading : state === 'pick' ? pick : today + photo;
head.insertAdjacentHTML('afterend', html);
sheet.showPopover();
})();
