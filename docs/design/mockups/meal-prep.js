// Mock-up of meal prep in the week plan (ADR 0043, plan docs/plans/auto-2026-12-08-meal-prep-design.md).
// Not shipped code: it rewrites the live week plan in the browser so the mock-up uses the real
// tokens and components. Render: start the app with demo data (skill check-ui), plan the
// gratin on Tuesday dinner, Wednesday lunch (as leftovers) and Saturday dinner, open /woche at
// 390 px in the week of Tuesday 8 December, set `window.MOCK_STATE` and evaluate this file,
// e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are German on
// purpose: they are draft wording for the locale files, not code strings.
//   week   /woche: the cooking day says how many portions and where they go, later meals
//          say "from the freezer" with the thaw hint, "Vorkochen" on the cooking day
//   sheet  "Vorkochen" sheet: later days to eat it, extra portions for the freezer, total
(() => {
const state = window.MOCK_STATE ?? 'week';
const icon = (d) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
const refresh = icon('<path d="M21 12a9 9 0 0 1-15.3 6.4L3 16"></path><path d="M3 12a9 9 0 0 1 15.3-6.4L21 8"></path><path d="M21 3v5h-5"></path><path d="M3 21v-5h5"></path>');
// New icon `snowflake` for Icon.razor (24b), Lucide-style like the others.
const snow = icon('<path d="M12 2v20M4.9 7l14.2 10M4.9 17 19.1 7"></path><path d="m9 4 3 2 3-2M9 20l3-2 3 2"></path>');
const clock = icon('<circle cx="12" cy="12" r="9"></circle><path d="M12 7v5l3 2"></path>');
const check = icon('<path d="m5 12 5 5 9-10"></path>');
const minus = icon('<path d="M5 12h14"></path>');
const plus = icon('<path d="M12 5v14M5 12h14"></path>');

const hint = (svg, text) => `<span class="plan-hint">${svg}<span>${text}</span></span>`;
const days = [...document.querySelectorAll('.plan-day')];
const day = (n) => days[n];
const meal = (n, i = 0) => day(n).querySelectorAll('.plan-meal')[i];

// Cooking day (Tuesday): one line for the whole batch, the histamine line, "Vorkochen".
const cook = meal(1);
cook.querySelectorAll('.plan-hint').forEach((h) => h.remove());
cook.querySelector('.plan-meal__link').insertAdjacentHTML('beforeend',
  hint(refresh, 'Koch 8 Portionen: 2 heute, 4 für Mi und Sa, 2 in den Tiefkühler.') +
  hint(clock, 'Was nicht heute gegessen wird, gleich nach dem Abkühlen portionsweise einfrieren: Im Kühlschrank bildet sich Histamin.'));
cook.querySelector('form').insertAdjacentHTML('beforebegin', `
<div class="plan-cook-once">
  <button type="button" class="btn btn--quiet btn--sm" aria-haspopup="dialog">${snow}Vorkochen<span class="visually-hidden"> (Kartoffelgratin mit Sahne)</span></button>
</div>`);

// Wednesday lunch: eaten from Tuesday's batch, taken out of the freezer the evening before.
const wed = meal(2);
wed.querySelectorAll('.plan-hint').forEach((h) => h.remove());
wed.querySelector('.plan-meal__link').insertAdjacentHTML('beforeend',
  hint(snow, 'Vorgekocht am Dienstag: Dafür kaufst du nichts ein.') +
  hint(clock, 'Heute Abend aus dem Tiefkühler in den Kühlschrank, morgen aufgewärmt essen.'));

// Saturday: the same, from the freezer.
const sat = meal(5);
sat.querySelector('.plan-meal__link').insertAdjacentHTML('beforeend',
  hint(snow, 'Vorgekocht am Dienstag: Dafür kaufst du nichts ein.') +
  hint(clock, 'Freitagabend aus dem Tiefkühler in den Kühlschrank legen.'));
sat.querySelector('form').insertAdjacentHTML('beforebegin', `
<div class="plan-cook-once">
  <button type="button" class="btn btn--quiet btn--sm" aria-pressed="true">${refresh}Doch frisch kochen<span class="visually-hidden"> (Kartoffelgratin mit Sahne)</span></button>
</div>`);

// The shopping hint counts the batch once.
const shopHint = document.querySelector('.plan-shop .hint');
if (shopHint) {
  shopHint.textContent = '3 Gerichte zum Kochen ab heute (der Gratin einmal, für 8 Portionen), mit Ersatz passend für die Leute am Tisch.';
}

if (state === 'week') {
  cook.scrollIntoView({ block: 'start' });
  window.scrollBy(0, -80);
}

if (state === 'sheet') {
  const dayChip = (label, sub, on) => `
<label class="chip">
  <input type="checkbox" class="visually-hidden" ${on ? 'checked' : ''} />
  <span class="chip__check">${check}</span>${label}${sub ? ` <span class="meal-prep__sub">${sub}</span>` : ''}
</label>`;
  document.body.insertAdjacentHTML('beforeend', `
<style>
  .meal-prep { display: grid; gap: var(--space-4); }
  .meal-prep__section { display: grid; gap: var(--space-2); }
  .meal-prep__label { font-weight: 600; }
  .meal-prep__sub { color: var(--color-text-2); }
  .meal-prep__freezer { display: flex; align-items: center; justify-content: space-between; gap: var(--space-3); }
  .meal-prep__total { margin: 0; }
  .meal-prep__actions { display: grid; gap: var(--space-2); }
</style>
<div id="meal-prep-sheet" popover class="sheet" aria-labelledby="meal-prep-title">
  <div class="sheet__head">
    <h2 id="meal-prep-title" class="sheet__title">Vorkochen: Kartoffelgratin mit Sahne</h2>
    <button type="button" class="btn btn--quiet">Abbrechen</button>
  </div>
  <form class="meal-prep">
    <p class="hint">Einmal kochen, an mehreren Tagen essen. Was du hier wählst, kaufst du nur einmal ein, für den Kochtag.</p>
    <fieldset class="meal-prep__section">
      <legend class="meal-prep__label">Wann gibt's das nochmal?</legend>
      <div class="chip-choices">
        ${dayChip('Mi', 'Mittag', true)}
        ${dayChip('Do', '', false)}
        ${dayChip('Fr', '', false)}
        ${dayChip('Sa', 'Abend', true)}
        ${dayChip('So', '', false)}
        ${dayChip('Mo 14.', '', false)}
        ${dayChip('Di 15.', '', false)}
      </div>
      <p class="hint">Neue Tage kommen als Abendessen in den Plan, wie heute.</p>
    </fieldset>
    <div class="meal-prep__section">
      <div class="meal-prep__freezer">
        <span id="meal-prep-extra" class="meal-prep__label">Zusätzlich einfrieren</span>
        <div class="stepper" role="group" aria-labelledby="meal-prep-extra">
          <button type="button" class="stepper__btn" aria-label="Eine Portion weniger">${minus}</button>
          <output class="stepper__value" aria-live="polite">2</output>
          <button type="button" class="stepper__btn" aria-label="Eine Portion mehr">${plus}</button>
        </div>
      </div>
      <p class="hint">Portionen ohne Tag, für später. Sie stehen dann unter „Zu Hause“ im Tiefkühler.</p>
    </div>
    <p class="meal-prep__total"><strong>Du kochst 8 Portionen</strong> (2 Personen pro Mahlzeit, mit Ersatz passend für alle am Tisch).</p>
    ${hint(clock, 'Für Histamin: gleich nach dem Abkühlen einfrieren, im Kühlschrank auftauen und am selben Tag essen.')}
    <div class="meal-prep__actions">
      <button type="button" class="btn btn--primary btn--block">Speichern</button>
    </div>
  </form>
</div>`);
  document.getElementById('meal-prep-sheet').showPopover();
}
})();
