// Mock-up of reminders (ADR 0049, plan docs/plans/auto-2026-12-08-reminders-design.md).
// Not shipped code: it rewrites live pages in the browser so the mock-up uses the real tokens
// and components. Render: start the app with demo data (skill check-ui), open the page named
// below at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are
// draft wording for the locale files, not code strings.
//   settings  /profile: row "Erinnerungen" in the section "App", next to the language
//   page      /profile: the page /profile/erinnerungen (device state, switch, hour, kinds)
//   push      /: the today card with its quiet bell link, and the digest as a notification
(() => {
const state = window.MOCK_STATE ?? 'settings';
const icon = (d) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
const bell = icon('<path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9"></path><path d="M10.3 21a1.94 1.94 0 0 0 3.4 0"></path>');
const chevron = icon('<path d="m9 18 6-6-6-6"></path>');

if (state === 'settings') {
  const list = document.querySelector('#app .list');
  list.insertAdjacentHTML('beforeend', `
<li><a href="/profile/erinnerungen" class="row row--compact">
  <span class="row__body"><span class="row__title">Erinnerungen</span>
  <span class="row__meta settings__meta">17 Uhr · frisch kaufen, auftauen</span></span>${chevron.replace('class="icon"', 'class="icon row__chevron"')}
</a></li>`);
  list.scrollIntoView({ block: 'center' });
}

if (state === 'page') {
  const kind = (name, example, on, soon) => `
<label class="check-row" style="display:flex;gap:var(--space-3);align-items:flex-start;padding:var(--space-3) 0;${soon ? 'opacity:.6' : ''}">
  <input type="checkbox" ${on ? 'checked' : ''} ${soon ? 'disabled' : ''} style="width:1.25rem;height:1.25rem;margin-top:2px">
  <span><span style="font-weight:var(--weight-medium)">${name}</span><br>
  <span class="hint">${example}</span></span>
</label>`;
  document.querySelector('main').innerHTML = `
<div class="narrow">
<a href="/profile" class="back-link">${icon('<path d="m15 18-6-6 6-6"></path>')}Einstellungen</a>
<header class="page-header">
  <h1 class="page-title">Erinnerungen</h1>
  <p class="page-subtitle">Höchstens eine am Tag, nur wenn es etwas zu tun gibt.</p>
</header>
<section class="section">
  <div class="notice notice--info"><p>Auf dem iPhone geht das nur aus der App auf dem Home-Bildschirm.</p></div>
  <label class="row row--compact" style="justify-content:space-between">
    <span class="row__title">Auf diesem Handy erinnern</span>
    <input type="checkbox" role="switch" checked style="width:3rem;height:1.75rem">
  </label>
  <p class="settings__label" style="margin-top:var(--space-4)">Um wie viel Uhr?</p>
  <nav class="segmented segmented--fill" aria-label="Uhrzeit">
    <a class="segmented__item">7 Uhr</a><a class="segmented__item">12 Uhr</a>
    <a class="segmented__item" aria-current="page">17 Uhr</a><a class="segmented__item">20 Uhr</a>
  </nav>
</section>
<section class="section">
  <h2 class="section__title">Woran?</h2>
  ${kind('Frisch kaufen', 'Fisch für Donnerstag erst am Tag selbst kaufen.', true, false)}
  ${kind('Auftauen', 'Den Lachs für morgen heute Abend in den Kühlschrank legen.', true, false)}
  ${kind('Offen zu lange', 'Thunfisch, seit 2 Tagen offen: bald aufbrauchen. Kommt mit «Zu Hause».', false, true)}
  ${kind('Aus dem Tiefkühler', 'Bolognese, eingefroren am 12. Okt.: diese Woche essen. Kommt mit dem Vorkochen.', false, true)}
  <p class="hint">Gilt für dich (Marvin) auf diesem Gerät. Andere schalten es auf ihrem Handy selbst ein.</p>
</section>
</div>`;
}

if (state === 'push') {
  document.querySelector('main').insertAdjacentHTML('afterbegin', `
<div style="margin:var(--space-3) 0 var(--space-4);padding:var(--space-3) var(--space-4);border-radius:var(--radius-lg);background:var(--color-surface-2, var(--color-surface));box-shadow:var(--shadow-2, 0 2px 12px rgba(0,0,0,.15))">
  <p class="hint" style="margin:0 0 var(--space-1)">DAOlicious · 17:00</p>
  <p style="margin:0;font-weight:var(--weight-strong)">Für morgen</p>
  <p style="margin:0">Lachs heute Abend in den Kühlschrank legen. Fisch für Donnerstag erst am Tag kaufen.</p>
</div>`);
  const card = document.querySelector('.today-card');
  if (card) {
    card.insertAdjacentHTML('beforeend', `
<a href="/profile/erinnerungen" class="btn btn--quiet btn--sm" style="margin-top:var(--space-2)">${bell}Auch als Erinnerung</a>`);
  }
  window.scrollTo(0, 0);
}
})();
