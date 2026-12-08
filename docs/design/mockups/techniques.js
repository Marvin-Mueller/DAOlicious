// Mock-up of technique how-tos in the cooking mode (ADR 0054, plan
// docs/plans/auto-2026-12-08-techniques-design.md). Not shipped code: it rewrites the live
// cooking page in the browser so the mock-up uses the real tokens and components. Render:
// start the app with demo data (skill check-ui), open
// `/recipe/yellow-pasta-cremefraiche/kochen#schritt-4` at 390 px, set `window.MOCK_STATE`
// and evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light and dark.
// The UI texts are German on purpose: they are draft wording for the locale files and the
// first how-to file, not code strings.
//   step   the step screen with the "So geht's" row under the step text
//   sheet  the how-to sheet open over the step
//   help   the help page's "Hintergründe" with the second group "Küchentechniken"
(() => {
const state = window.MOCK_STATE ?? 'step';
const style = `
<style id="mock-techniques">
  .cook-step__howto { display: grid; gap: var(--space-1); margin: var(--space-4) 0 0; padding: 0; list-style: none; }
  .howto-link { display: inline-flex; align-items: center; gap: var(--space-2); min-height: 44px; padding: 0 var(--space-3);
    border: 1px solid var(--color-line); border-radius: var(--radius-pill, 999px); background: var(--color-surface);
    color: var(--color-text); font: inherit; font-size: var(--text-sm); cursor: pointer; }
  .howto-link .icon { width: 1.1rem; height: 1.1rem; color: var(--color-accent); }
  .howto-link strong { font-weight: var(--weight-strong); }
  .howto { display: grid; gap: var(--space-3); font-size: var(--text-md); line-height: 1.5; }
  .howto p { margin: 0; }
  .howto ol { margin: 0; padding-left: 1.25rem; display: grid; gap: var(--space-2); }
  .howto__more { font-size: var(--text-sm); }
  .help-group { margin: var(--space-4) 0 var(--space-1); font-size: var(--text-sm); font-weight: var(--weight-strong); color: var(--color-text-2); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

const book = '<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z" /><path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3" /><path d="M9 7.5h6" /></svg>';

const chevron = '<svg class="icon row__chevron" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="m9 6 6 6-6 6" /></svg>';

if (state === 'help') {
  const section = document.getElementById('wissen');
  const list = section?.querySelector('.list');
  list?.insertAdjacentHTML('afterend', `
<p class="help-group">Küchentechniken</p>
<ul class="list">
  ${['Anschwitzen', 'Unterheben', 'Blind backen', 'Pochieren'].map(t => `
  <li><a href="#" class="row row--compact"><span class="row__body"><span class="row__title">${t}</span><span class="row__meta">1 Min. Lesezeit</span></span>${chevron}</a></li>`).join('')}
</ul>`);
  section?.querySelector('.list')?.lastElementChild?.scrollIntoView({ block: 'start' });
  window.scrollBy(0, -80);
  return;
}

// The screen whose text holds the tagged word ("anschwitzen", ADR 0054 decision 2).
const screen = [...document.querySelectorAll('.cook-step')]
  .find(li => li.querySelector('.cook-step__text')?.textContent.includes('anschwitzen'));
screen.querySelector('.cook-step__text').insertAdjacentHTML('afterend', `
<ul class="cook-step__howto" aria-label="Küchentechnik">
  <li><button type="button" class="howto-link" popovertarget="howto-sweat">${book}<span>So geht's: <strong>Anschwitzen</strong></span></button></li>
</ul>`);
document.body.insertAdjacentHTML('beforeend', `
<div id="howto-sweat" popover class="sheet" aria-labelledby="howto-sweat-title">
  <div class="sheet__head">
    <h2 id="howto-sweat-title" class="sheet__title">Anschwitzen</h2>
    <button type="button" class="btn btn--quiet" popovertarget="howto-sweat" popovertargetaction="hide">Fertig</button>
  </div>
  <div class="howto">
    <p>Zwiebeln, Knoblauch oder Gemüse werden bei mittlerer Hitze in wenig Fett weich und glasig, ohne braun zu werden.</p>
    <ol>
      <li>Fett in der Pfanne warm werden lassen, nicht rauchen lassen.</li>
      <li>Zutat dazugeben und oft rühren.</li>
      <li>Wenn sie glasig ist und duftet, geht es weiter. Braune Ränder heissen: Hitze runter.</li>
    </ol>
    <p class="hint">Knoblauch wird schnell bitter: lieber 30 Sekunden als 2 Minuten.</p>
    <a href="#" class="howto__more">Ganzer Artikel</a>
  </div>
</div>`);
if (state === 'sheet') document.getElementById('howto-sweat').showPopover();
})();
