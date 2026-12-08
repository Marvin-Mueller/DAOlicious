// Mock-up of "Überrasch mich" in the "Woche füllen" block (ADR 0057, plan
// docs/plans/auto-2026-12-08-surprise-design.md). Not shipped code: it rewrites the live
// week plan in the browser so the mock-up uses the real tokens and components. Render:
// start the app with demo data (skill check-ui), open `/woche` at 390 px, set
// `window.MOCK_STATE` and evaluate this file, e.g. with Playwright `page.evaluate(...)`, in
// light and dark. The UI texts are German on purpose: they are draft wording for the locale
// files, not code strings.
//   button  the quiet second button under "Woche füllen" with its hint
//   done    the notices after a tap that planned two dishes and left evenings open
(() => {
const state = window.MOCK_STATE ?? 'button';
const icon = (paths) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const star = icon('<path d="m12 3.5 2.6 5.3 5.9.9-4.3 4.1 1 5.8L12 16.9l-5.2 2.7 1-5.8-4.3-4.1 5.9-.9z" />');
const form = document.querySelector('form.plan-fill');
if (!form) { return 'no fill form: the shown week has no open evening'; }

if (state === 'button') {
  form.insertAdjacentHTML('beforeend', `
    <button type="submit" name="mode" value="geschmeckt" class="btn btn--quiet btn--block" data-tour="plan-surprise">${star}Überrasch mich</button>
    <p class="hint">Nur Gerichte, denen alle 4 oder 5 Sterne gegeben haben, passend für Standard.</p>`);
}

if (state === 'done') {
  form.insertAdjacentHTML('beforebegin', `
    <div class="notice notice--success" role="status"><div class="notice__body"><span>2 Gerichte eingeplant, die allen geschmeckt haben. Die übrigen Abende sind noch frei.</span></div></div>`);
  form.insertAdjacentHTML('beforeend', `
    <button type="submit" name="mode" value="geschmeckt" class="btn btn--quiet btn--block" data-tour="plan-surprise">${star}Überrasch mich</button>
    <p class="hint">Nur Gerichte, denen alle 4 oder 5 Sterne gegeben haben, passend für Standard.</p>`);
}
return 'ok';
})();
