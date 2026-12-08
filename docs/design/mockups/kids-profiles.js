// Mock-up of kids profiles (ADR 0045, plan docs/plans/auto-2026-12-08-kids-design.md).
// Not shipped code: it rewrites the live pages in the browser so the mock-up uses the real
// tokens and components. Render: start the app with demo data (skill check-ui), open the
// page at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are
// draft wording for the locale files, not code strings.
//   person   /profile/person/standard: "Alter" choice and "Mag es mild" under the name
//   recipe   /recipe/<id>: "Für 2 Erwachsene und 1 Kind" and a "Scharf für Mia" taste note
//   cook     /recipe/<id>/kochen: "Kinder können mithelfen" on a step
(() => {
const state = window.MOCK_STATE ?? 'person';

const toggle = (field, label, hint, on) => `
<label class="toggle toggle--master" for="${field}">
  <span class="toggle__text"><span>${label}</span><span class="toggle__hint">${hint}</span></span>
  <input type="checkbox" role="switch" class="switch" id="${field}" name="${field}" value="true" ${on ? 'checked' : ''} />
</label>`;

const bands = [['Adult', 'Erwachsen (ab 13 Jahren)'], ['Older', 'Kind, 10 bis 12 Jahre'], ['School', 'Kind, 7 bis 9 Jahre'], ['Small', 'Kind, 4 bis 6 Jahre'], ['Toddler', 'Kind, 1 bis 3 Jahre']];

if (state === 'person') {
  const name = document.querySelector('#name');
  name.value = 'Mia';
  const age = `
<fieldset class="group__set">
  <legend class="group__legend">Kind oder erwachsen</legend>
  <p class="hint">Für Kinderportionen. Die Mengen folgen den D-A-CH-Richtwerten, Unverträglichkeiten gelten wie bei Erwachsenen.</p>
  <div class="field">
    <label for="ageGroup" class="field__label">Alter</label>
    <select id="ageGroup" name="ageGroup" class="input">
      ${bands.map(([v, l]) => `<option value="${v}" ${v === 'Small' ? 'selected' : ''}>${l}</option>`).join('')}
    </select>
  </div>
  <p class="hint">Mia isst etwa die Hälfte einer Erwachsenenportion.</p>
  <div class="group__set">${toggle('mild', 'Mag es mild', 'Rezepte mit Chili und anderem Scharfem bekommen einen Hinweis. Die Ampel bleibt gleich.', true)}</div>
</fieldset>`;
  const household = [...document.querySelectorAll('.group__set')].find(s => s.querySelector('#household'));
  household.insertAdjacentHTML('afterend', age);
  document.querySelector('#ageGroup').closest('fieldset').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -140);
} else if (state === 'recipe') {
  document.querySelector('.portions__for').textContent = 'Für 2 Erwachsene und 1 Kind';
  const summary = document.querySelector('.portions__summary');
  summary.firstChild.textContent = 'Rezept: 4 Portionen · ihr braucht 2½ ';
  const taste = `
<section class="taste" aria-labelledby="mock-taste">
  <h2 id="mock-taste" class="taste__title">Geschmack</h2>
  <ul class="taste__list">
    <li><strong>Scharf für Mia</strong> <span class="taste__line">Im Rezept: 1 Chilischote</span></li>
  </ul>
  <p class="hint">Kinderportion vor dem Würzen abnehmen oder am Tisch nachwürzen. Nur zur Info, die Ampel bleibt gleich.</p>
</section>`;
  const existing = document.querySelector('.taste');
  if (existing) existing.outerHTML = taste;
  else document.querySelector('.portions').insertAdjacentHTML('afterend', taste);
  document.querySelector('.portions').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -120);
} else {
  const steps = [...document.querySelectorAll('.cook-step')];
  steps.forEach(s => s.classList.remove('is-current'));
  const step = steps.find(s => s.querySelector('.cook-step__text')?.textContent.includes('abspülen')) ?? steps[1];
  step.classList.add('is-current');
  // Draft step text that the keyword rule would tag (cold water, no heat, no knife).
  step.querySelector('.cook-step__text').textContent = 'Basmatireis in einem Sieb unter kaltem Wasser abspülen, bis das Wasser klar ist.';
  step.querySelector('.cook-step__label').insertAdjacentHTML('afterend',
    '<p class="hint cook-step__kids">Kinder können mithelfen</p>');
  const first = steps[0];
  first.querySelector('.hint')?.insertAdjacentHTML('afterend',
    '<p class="hint">Schritte zum Mithelfen sind markiert. Was dein Kind schon kann, entscheidest du.</p>');
}
})();
