// Mock-up of "One pot, two portions" (docs/features/split-portion.md): Robin avoids lactose, the
// others do not, and the crème fraîche goes into the pan late (step 4), so Robin's portion can be
// taken out before. Not shipped code: it rewrites the live page in the browser so the mock-up uses
// the real tokens and components. Render: start the app with demo data (skill check-ui), open
// `/recipe/yellow-pasta-cremefraiche` (states why, sheet, adapted) or
// `/recipe/yellow-pasta-cremefraiche/cook` (state cook) at 390 px, set `window.MOCK_STATE` and
// evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts
// are German on purpose: they are draft wording for the locale files. Names are made up.
//   why      the "Why?" row offers the split as a quiet second line under the substitute
//   sheet    the substitute sheet with the group "Portion abnehmen" and its pick
//   adapted  after the pick: the original for the others, a sub-line for Robin's portion
//   cook     cooking mode, step 4: the note "Zuerst: Robins Portion abnehmen" before the text
(() => {
const state = window.MOCK_STATE ?? 'why';
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-split">
  .why__split { display: flex; gap: var(--space-2); align-items: flex-start; margin: var(--space-1) 0 0; }
  .why__split .icon { width: 1rem; height: 1rem; flex-shrink: 0; margin-top: 0.75em; color: var(--color-text-2); }
  .why__split .swap-link { min-height: 44px; text-align: left; font-weight: 500; }
  .split-what { margin: 0 0 var(--space-3); }
  .ingredients__portion { display: flex; gap: var(--space-2); margin: var(--space-1) 0 0 var(--space-5);
    color: var(--color-text-2); font-size: var(--text-sm); }
  .ingredients__portion mark { background: none; color: var(--color-text); font-weight: 600; }
</style>`);

const icon = (paths) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const users = icon('<circle cx="9" cy="8" r="3.25" /><path d="M3.5 19a5.5 5.5 0 0 1 11 0" /><circle cx="17" cy="9" r="2.5" /><path d="M16 14.2a4.5 4.5 0 0 1 4.5 4.8" />');

if (state === 'cook') {
  const steps = [...document.querySelectorAll('.cook-step')];
  const step = steps.find(li => li.querySelector('.cook-step__label')?.textContent.trim().startsWith('Schritt 4'));
  if (!step) { return 'no step 4: open the cooking mode'; }
  steps.forEach(li => li.classList.toggle('is-current', li === step));
  step.querySelector('.cook-step__text').insertAdjacentHTML('beforebegin',
    `<p class="cook-step__note">${users}<span>Zuerst: Robins Portion aus der Pfanne nehmen und warm stellen. Sie bekommt 75 g Kokosmilch statt Crème fraîche.</span></p>`);
  // The others keep the original, so the step text is not rewritten; the line names both portions.
  step.querySelector('.cook-step__text').textContent =
    'Hitze reduzieren, Crème fraîche einrühren und kurz aufwärmen. Mit Salz und Pfeffer abschmecken.';
  step.querySelector('.shop-item__name').innerHTML = '150 g Crème fraîche';
  step.querySelector('.shop-item__note').innerHTML = `${users}Für Robins Portion: 75 g <mark class="adapted">Kokosmilch</mark>`;
  window.scrollTo(0, 0);
  return 'ok';
}

const row = [...document.querySelectorAll('.why__item')].find(li => li.textContent.includes('Crème fraîche'));
if (!row) { return 'no crème fraîche row: open the demo pasta'; }
row.querySelector('.why__reason').textContent = 'Robin: viel Laktose.';
const sheet = row.querySelector('.swap-sheet');

if (state === 'why' || state === 'sheet') {
  row.querySelector('.why__reason').insertAdjacentHTML('afterend', `
    <p class="why__split">${users}<button type="button" class="swap-link">Oder: Robins Portion vor Schritt 4 abnehmen.</button></p>`);
}

if (state === 'why') {
  row.scrollIntoView({ block: 'center' });
  return 'ok';
}

if (state === 'sheet') {
  sheet.querySelector('.swap-sheet__group').insertAdjacentHTML('beforebegin', `
    <h3 class="swap-sheet__group">Portion abnehmen</h3>
    <p class="split-what">Die anderen essen das Original. Robins Portion kommt vor Schritt 4 aus der Pfanne und bekommt 75 g Kokosmilch.</p>
    <dl class="facts"><dt>Für alle anderen</dt><dd>150 g Crème fraîche</dd><dt>Für Robin</dt><dd>75 g Kokosmilch (vollfett)</dd></dl>
    <button type="button" class="btn btn--primary btn--block">Für dieses Rezept so machen</button>`);
  sheet.showPopover();
  return 'ok';
}

// adapted: the household picked the split for this recipe.
const line = [...document.querySelectorAll('.ingredients__item')].find(li => li.textContent.includes('Kokosmilch'));
line.className = 'ingredients__item ingredients__item--adapted';
line.querySelector('label > span').innerHTML =
  `150 g Crème fraîche <span class="adapted__was">ohne Robins Portion</span>
   <span class="ingredients__portion">${users}<span>Für Robins Portion: <mark class="adapted">75 g Kokosmilch</mark></span></span>`;
line.scrollIntoView({ block: 'center' });
return 'ok';
})();
