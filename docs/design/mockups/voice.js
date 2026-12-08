// Mock-up of voice in the cooking mode (ADR 0043, plan
// docs/plans/auto-2026-12-08-voice-design.md). Not shipped code: it rewrites the live
// cooking mode in the browser so the mock-up uses the real tokens and components. Render:
// start the app with demo data (skill check-ui), open /recipe/<id>/kochen#schritt-1 at
// 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are
// draft wording for the locale files, not code strings.
//   intro      first switch-on: the sheet with the commands and the privacy line
//   listening  switch on (ring), read-aloud button at the step, status pill "Weiter"
(() => {
const state = window.MOCK_STATE ?? 'listening';
// Proposed icon `mic` for Icon.razor (same stroke style as the other icons).
const mic = `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><rect x="9" y="3" width="6" height="11" rx="3"></rect><path d="M5 11a7 7 0 0 0 14 0"></path><path d="M12 18v3"></path></svg>`;
// Proposed icon `speaker` for read-aloud.
const play = `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="M4 9v6h4l5 4V5L8 9z"></path><path d="M16.5 8.5a5 5 0 0 1 0 7"></path><path d="M19 6a8.5 8.5 0 0 1 0 12"></path></svg>`;
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-voice">
  .cook-voice[aria-pressed="true"] { color: var(--color-accent); box-shadow: 0 0 0 2px var(--color-accent); border-radius: var(--radius-pill); }
  .cook-read { margin-inline-start: auto; }
  .cook-step__label.mock-row { display: flex; align-items: center; gap: var(--space-2); }
  .status-pill { position: fixed; top: calc(env(safe-area-inset-top) + var(--topbar-h) + var(--space-3)); left: 50%; z-index: 300;
    transform: translateX(-50%); margin: 0; padding: var(--space-1) var(--space-3); border-radius: var(--radius-pill);
    background: var(--color-surface-2); color: var(--color-text-2); font-size: var(--text-sm); box-shadow: var(--shadow-float); }
  .voice-intro__list { margin: var(--space-3) 0; padding-inline-start: var(--space-5); }
  .voice-intro__list li { margin-block: var(--space-1); }
</style>`);

const on = state === 'listening';
const awake = document.querySelector('.cook__bar [data-cook-awake]');
awake.insertAdjacentHTML('afterend', `<button type="button" class="icon-btn cook-voice" aria-pressed="${on}" aria-label="${on ? 'Sprachsteuerung ausschalten' : 'Sprachsteuerung einschalten'}">${mic}</button>`);

const step = document.querySelector('.cook-step.is-current .cook-step__label') ?? document.querySelector('.cook-step__label');
step.classList.add('mock-row');
step.insertAdjacentHTML('beforeend', `<button type="button" class="icon-btn cook-read" aria-label="Vorlesen">${play}</button>`);

if (on) document.body.insertAdjacentHTML('beforeend', '<p class="status-pill" role="status">Weiter</p>');

if (state === 'intro') {
  document.body.insertAdjacentHTML('beforeend', `
  <div id="voice-intro" popover class="sheet" aria-labelledby="voice-intro-title">
    <div class="sheet__head">
      <h2 id="voice-intro-title" class="sheet__title">Mit der Stimme kochen</h2>
      <button type="button" class="btn btn--quiet" popovertarget="voice-intro" popovertargetaction="hide">Abbrechen</button>
    </div>
    <p>Sag zum Beispiel:</p>
    <ul class="voice-intro__list">
      <li>„weiter“ oder „zurück“</li>
      <li>„vorlesen“</li>
      <li>„Timer starten“ oder „Timer stoppen“</li>
      <li>„Stopp“, um nicht mehr zuzuhören</li>
    </ul>
    <p class="hint">Was du sagst, bleibt auf dem Gerät. Nichts geht ins Internet.</p>
    <button type="button" class="btn btn--primary">Los geht's</button>
  </div>`);
  document.getElementById('voice-intro').showPopover();
}
})();
