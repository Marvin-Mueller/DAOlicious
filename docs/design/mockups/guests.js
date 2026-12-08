// Mock-up of cooking for guests (ADR 0047, plan
// docs/plans/auto-2026-12-08-guests-design.md). Not shipped code: it rewrites live pages in
// the browser so the mock-up uses the real tokens and components. Render: start the app with
// demo data (skill check-ui), open the page at 390 px, set `window.MOCK_STATE` and evaluate
// this file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are
// German on purpose: they are draft wording for the locale files, not code strings.
//   plan    /woche: today's dinner with the guest strip (two answers, link still open)
//   sheet   /woche: the "Gäste einladen" sheet for today's dinner, link ready to share
//   form    /einladung/x (any invalid token, only for the AuthLayout): the guest's form
//   thanks  /einladung/x: what the guest sees after sending
(() => {
const state = window.MOCK_STATE ?? 'plan';
const icon = (d) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
const users = icon('<path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2"></path><circle cx="9" cy="7" r="4"></circle><path d="M22 21v-2a4 4 0 0 0-3-3.9"></path><path d="M16 3.1a4 4 0 0 1 0 7.8"></path>');
const share = icon('<path d="M4 12v8a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-8"></path><path d="M16 6l-4-4-4 4"></path><path d="M12 2v13"></path>');
const copy = icon('<rect x="9" y="9" width="13" height="13" rx="2"></rect><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"></path>');
const check = icon('<path d="M20 6 9 17l-5-5"></path>');
const style = `
<style id="mock-guests">
  .plan-guests { display: grid; gap: var(--space-2); margin-block-start: var(--space-2); padding: var(--space-3); border-radius: var(--radius-md, 12px); background: var(--color-surface-2); }
  .plan-guests__head { display: flex; align-items: center; gap: var(--space-2); font-weight: 600; }
  .plan-guests__head .icon { width: 1.1em; height: 1.1em; flex: none; }
  .plan-guests__names { display: flex; flex-wrap: wrap; gap: var(--space-2); margin: 0; padding: 0; list-style: none; }
  .plan-guests__actions { display: flex; flex-wrap: wrap; gap: var(--space-2); }
  .guest-form__when { margin-block-start: var(--space-1); }
  .guest-privacy { display: grid; gap: var(--space-2); }
  .guest-done { display: grid; justify-items: center; gap: var(--space-3); text-align: center; padding-block: var(--space-6, 2rem); }
  .guest-done .icon { width: 2.5rem; height: 2.5rem; color: var(--color-accent, currentColor); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

// Today's dinner, planned for the household (the demo week plan is empty).
function planDinner() {
  const today = document.querySelector('.plan-day--today');
  today.querySelector('.plan-day__list')?.remove();
  today.querySelector('.plan-day__add').insertAdjacentHTML('beforebegin', `
<ul class="list plan-day__list">
  <li class="plan-meal">
    <a href="#" class="plan-meal__link">
      <span class="plan-meal__slot">Abendessen</span>
      <span class="plan-meal__title row__title">Ofengemüse mit Hirse</span>
      <span class="plan-meal__meta"><span class="verdict verdict--green"><span class="verdict__dot" aria-hidden="true"></span>Grün</span><span class="plan-meal__party">${users}Alle + Lena, Tom</span></span>
    </a>
  </li>
</ul>
<section class="plan-guests" aria-label="Gäste zum Abendessen">
  <p class="plan-guests__head">${users}Gäste zum Abendessen</p>
  <ul class="plan-guests__names">
    <li class="chip">Lena</li>
    <li class="chip">Tom</li>
  </ul>
  <p class="hint">2 Antworten. Der Link gilt bis heute Abend; danach werden die Angaben gelöscht.</p>
  <div class="plan-guests__actions">
    <button type="button" class="btn btn--secondary btn--sm">${share}Link teilen</button>
    <button type="button" class="btn btn--quiet btn--sm">Einladung beenden</button>
  </div>
</section>`);
  document.querySelector('.plan-empty')?.remove();
  document.querySelector('.plan-fill')?.remove();
  return today;
}

if (state === 'plan') {
  planDinner().scrollIntoView({ block: 'start' });
  window.scrollBy(0, -80);
}

if (state === 'sheet') {
  planDinner();
  document.querySelector('.plan-guests').remove();
  document.body.insertAdjacentHTML('beforeend', `
<div id="guest-sheet" popover class="sheet" aria-labelledby="guest-sheet-title">
  <div class="sheet__head">
    <h2 id="guest-sheet-title" class="sheet__title">Gäste einladen</h2>
    <button type="button" class="btn btn--quiet">Schliessen</button>
  </div>
  <p class="hint">Heute, Abendessen. Deine Gäste sagen im Link selbst, was sie nicht vertragen; die Ampel rechnet dann für alle am Tisch.</p>
  <fieldset class="group__set">
    <legend class="group__legend">Mahlzeit</legend>
    <div class="segmented segmented--fill segmented--radio">
      <label class="segmented__item"><input type="radio" name="meal" value="lunch" class="visually-hidden" />Mittagessen</label>
      <label class="segmented__item"><input type="radio" name="meal" value="dinner" class="visually-hidden" checked />Abendessen</label>
    </div>
  </fieldset>
  <div class="field">
    <label for="guest-link" class="field__label">Link für deine Gäste</label>
    <input id="guest-link" class="input" readonly value="https://daolicious.fly.dev/gast/7KQ2…" />
    <p class="field__hint">Gilt bis heute 23:59. Gäste sehen nur das Formular, keine Rezepte und keine Angaben von anderen.</p>
  </div>
  <div class="sheet__actions">
    <button type="button" class="btn btn--primary btn--block">${share}Link teilen</button>
    <button type="button" class="btn btn--secondary btn--block">${copy}Link kopieren</button>
  </div>
</div>`);
  document.getElementById('guest-sheet').showPopover();
}

if (state === 'form' || state === 'thanks') {
  const main = document.querySelector('.narrow.auth');
  main.innerHTML = state === 'form' ? `
<header class="page-header">
  <h1 class="page-title">Robin lädt dich zum Essen ein</h1>
  <p class="page-subtitle guest-form__when">Samstag, 12. Dezember, Abendessen</p>
</header>
<form class="form" method="post">
  <p class="hint">Sag kurz, was du nicht verträgst oder nicht magst. So kocht Robin etwas, das allen schmeckt.</p>
  <div class="field">
    <label for="g-name" class="field__label">Dein Name</label>
    <input id="g-name" class="input" value="Lena" autocomplete="given-name" maxlength="40" />
  </div>
  <fieldset class="group__set">
    <legend class="group__legend">Unverträglichkeiten</legend>
    <label class="toggle" for="g-hist"><span class="toggle__text"><span>Histamin</span></span><input type="checkbox" role="switch" class="switch" id="g-hist" checked /></label>
    <label class="toggle" for="g-lac"><span class="toggle__text"><span>Laktose</span></span><input type="checkbox" role="switch" class="switch" id="g-lac" /></label>
  </fieldset>
  <details class="audience__new">
    <summary class="audience__new-summary">Allergie oder Ernährung?</summary>
  </details>
  <div class="field">
    <label for="g-dislike" class="field__label">Mag ich nicht (freiwillig)</label>
    <input id="g-dislike" class="input" placeholder="z. B. Koriander, Pilze" />
  </div>
  <fieldset class="group__set guest-privacy">
    <legend class="group__legend">Deine Angaben</legend>
    <p class="hint">Nur Robins Haushalt sieht sie. Sie werden am Tag nach dem Essen gelöscht. Kein Konto nötig.</p>
    <label class="toggle" for="g-ok"><span class="toggle__text"><span>Einverstanden</span><span class="toggle__hint">Robin darf meine Angaben für dieses Essen nutzen.</span></span><input type="checkbox" role="switch" class="switch" id="g-ok" checked /></label>
    <label class="toggle" for="g-keep"><span class="toggle__text"><span>Für nächstes Mal behalten</span><span class="toggle__hint">Robin muss dich dann nicht noch einmal fragen.</span></span><input type="checkbox" role="switch" class="switch" id="g-keep" /></label>
  </fieldset>
  <button type="submit" class="btn btn--primary btn--block">Senden</button>
</form>` : `
<div class="guest-done" role="status">
  ${check}
  <h1 class="page-title">Danke, Lena!</h1>
  <p class="page-subtitle">Robin weiss jetzt Bescheid. Bis Samstagabend kannst du deine Angaben hier noch ändern.</p>
  <a href="#" class="btn btn--secondary">Angaben ändern</a>
</div>`;
}
})();
