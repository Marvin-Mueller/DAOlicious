// Mock-up of the report contents choice (ADR 0051, plan docs/plans/auto-2026-12-08-care-share-design.md).
// Not shipped code: it rewrites the live report page in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), open
// /tagebuch/bericht?person=standard at 390 px, set `window.MOCK_STATE` and evaluate this
// file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are
// German on purpose: they are draft wording for the locale files, not code strings.
//   tools    report page: "Inhalt" next to the print button, summary line of the parts
//   sheet    the "Inhalt" sheet open
//   footer   end of the report with the line that says what the document contains
(() => {
const state = window.MOCK_STATE ?? 'tools';
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-doctor-report">
  .report-parts { margin-top: var(--space-2); font-size: var(--text-sm); color: var(--color-text-2); }
  .report-footer { margin-top: var(--space-6); padding-top: var(--space-3); border-top: 1px solid var(--color-border); font-size: var(--text-sm); color: var(--color-text-2); }
  .switch-row { display: flex; align-items: center; justify-content: space-between; gap: var(--space-3); min-height: var(--tap-min); }
  .switch-row + .switch-row { border-top: 1px solid var(--color-border); }
  .switch-row--sub { padding-left: var(--space-4); }
  .switch-row small { display: block; color: var(--color-text-2); font-size: var(--text-sm); }
</style>`);

const tools = document.querySelector('.diary-report__tools');
const print = tools.querySelector('[data-print]');
print.hidden = false;
print.insertAdjacentHTML('beforebegin', `<button type="button" class="btn btn--secondary" popovertarget="report-parts-sheet">Inhalt</button>`);
tools.insertAdjacentHTML('afterend', `<p class="report-parts">Mit Einstellungen, Übersicht und Hinweisen, allen Einträgen. Ohne Notizen und Nährwerte.</p>`);

const row = (id, label, on, hint = '', sub = false) => `
  <label class="switch-row${sub ? ' switch-row--sub' : ''}" for="${id}">
    <span>${label}${hint ? `<small>${hint}</small>` : ''}</span>
    <input id="${id}" type="checkbox" role="switch" class="switch" ${on ? 'checked' : ''} />
  </label>`;
document.body.insertAdjacentHTML('beforeend', `
<div id="report-parts-sheet" popover class="sheet" aria-labelledby="report-parts-title">
  <div class="sheet__head">
    <h2 id="report-parts-title" class="sheet__title">Was in den Bericht kommt</h2>
    <button type="button" class="btn btn--quiet" popovertarget="report-parts-sheet" popovertargetaction="hide">Fertig</button>
  </div>
  <form class="form" onsubmit="return false">
    ${row('part-settings', 'Einstellungen', true, 'Unverträglichkeiten, Phase, Tests, verträgt und verträgt nicht')}
    ${row('part-overview', 'Übersicht und Hinweise', true)}
    ${row('part-nutrition', 'Nährwerte', false)}
    ${row('part-entries', 'Alle Einträge', true)}
    ${row('part-notes', 'Mit Notizen', false, 'Notizen bleiben draussen, ausser du schaltest sie ein.', true)}
    <p class="hint">Du entscheidest, was deine Ärztin oder dein Arzt sieht. Der Bericht bleibt bei dir, bis du ihn druckst oder als PDF teilst.</p>
    <div class="sheet__actions"><button type="submit" class="btn btn--primary">Übernehmen</button></div>
  </form>
</div>`);

// The report follows the choice: nutrition is off by default, so its section is gone.
[...document.querySelectorAll('.diary-report h2')].filter(h => /Nährwerte/.test(h.textContent)).forEach(h => h.closest('section').remove());

if (state === 'sheet') document.getElementById('report-parts-sheet').showPopover();
if (state === 'footer') {
  document.querySelector('.diary-report').insertAdjacentHTML('beforeend',
    `<p class="report-footer">Erstellt am 8.12.2026 um 10:24 für Standard, 4 Wochen. Enthält Einstellungen, Übersicht und Hinweise, alle Einträge. Notizen und Nährwerte weggelassen.</p>`);
  window.scrollTo(0, document.body.scrollHeight);
} else {
  window.scrollTo(0, 0);
}
})();
