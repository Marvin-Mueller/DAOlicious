// Mock-up of the travel mode (ADR 0046, plan docs/plans/auto-2026-12-08-travel-design.md).
// Not shipped code: it rewrites the live eating-out page in the browser so the mock-up uses
// the real tokens and components. Render: start the app with demo data (skill check-ui), open
// /auswaerts?sprache=it at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with
// Playwright `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they
// are draft wording for the locale files, not code strings. Words and dishes are examples
// for a party with histamine and lactose, not reviewed data.
//   labels   Küchenkarte segment: "Auf Etiketten im Laden (Italienisch)" open under the card
//   dishes   Speisekarte segment: "Typisch in Italien" below the (empty) photographed menus
(() => {
const state = window.MOCK_STATE ?? 'labels';
const svg = d => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${d}</svg>`;
const check = svg('<path d="m5 12.5 4.5 4.5L19 7.5"></path>');
const alert = svg('<path d="M12 9v4"></path><path d="M12 17h.01"></path><path d="M10.3 3.9 2.4 18a2 2 0 0 0 1.7 3h15.8a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z"></path>');
const chevron = svg('<path d="m6 9 6 6 6-6"></path>');
const camera = svg('<path d="M4 8h3l2-3h6l2 3h3v11H4z"></path><circle cx="12" cy="13" r="3.5"></circle>');

document.head.insertAdjacentHTML('beforeend', `
<style id="mock-travel">
  .eat-segments { margin-top: var(--space-4); }
  .label-words { margin-top: var(--space-6); border-top: 1px solid var(--color-line); }
  .label-words > summary { cursor: pointer; list-style: none; min-height: var(--tap-min); display: flex; align-items: center; justify-content: space-between; gap: var(--space-2); font-weight: var(--weight-strong); }
  .label-words > summary::-webkit-details-marker { display: none; }
  .label-words > summary .icon { width: 1.25rem; height: 1.25rem; color: var(--color-text-2); transition: transform var(--dur) var(--ease); }
  .label-words[open] > summary .icon { transform: rotate(180deg); }
  .label-words__group { display: flex; align-items: center; gap: var(--space-2); margin: var(--space-3) 0 var(--space-2); font-size: var(--text-sm); color: var(--color-text-2); }
  .label-words__group .icon { width: 1rem; height: 1rem; }
  .word-tags { display: flex; flex-wrap: wrap; gap: var(--space-2); list-style: none; padding: 0; margin: 0; }
  .word-tag { display: inline-flex; align-items: baseline; gap: var(--space-1); padding: var(--space-1) var(--space-3); border-radius: var(--radius-pill); background: var(--color-surface-2); font-size: var(--text-sm); }
  .word-tag__word { font-weight: var(--weight-strong); color: var(--color-text); }
  .word-tag__gloss { color: var(--color-text-2); }
  .travel-dishes { margin-top: var(--space-8); }
  .travel-dishes h2 { font-size: var(--text-lg); margin: 0 0 var(--space-1); }
  .dish-list { list-style: none; padding: 0; margin: var(--space-4) 0 0; }
  .dish { padding: var(--space-3) 0; border-top: 1px solid var(--color-line); }
  .dish__name { font-weight: var(--weight-strong); }
  .dish__about { color: var(--color-text-2); font-size: var(--text-sm); }
  .dish__estimate { display: flex; align-items: flex-start; gap: var(--space-2); margin-top: var(--space-1); font-size: var(--text-sm); }
  .dish__estimate .icon { width: 1rem; height: 1rem; flex: none; margin-top: 0.15em; }
  .dish__estimate--ask { color: var(--color-warn); }
  .dish__estimate--not { color: var(--color-stop); }
  .eat-offline { display: flex; gap: var(--space-2); align-items: center; }
</style>`);

const main = document.querySelector('.narrow');
const languages = main.querySelector('.eat__languages');
languages.insertAdjacentHTML('afterend', `<p class="hint eat-offline">Bleibt auf dem Handy, auch ohne Netz: Italiano</p>`);
const offline = main.querySelector('.eat-offline');
offline.insertAdjacentHTML('afterend', `
<nav class="segmented segmented--fill eat-segments" aria-label="Auswärts essen">
  <a href="#" class="segmented__item" ${state === 'labels' ? 'aria-current="page"' : ''}>Küchenkarte</a>
  <a href="#" class="segmented__item" ${state === 'dishes' ? 'aria-current="page"' : ''}>Speisekarte</a>
</nav>`);

const tags = list => `<ul class="word-tags">${list.map(([w, g]) => `<li class="word-tag"><span class="word-tag__word" lang="it">${w}</span><span class="word-tag__gloss">${g}</span></li>`).join('')}</ul>`;

if (state === 'labels') {
  main.querySelector('.eat__actions').insertAdjacentHTML('afterend', `
<details class="label-words" open>
  <summary>Auf Etiketten im Laden (Italienisch)${chevron}</summary>
  <p class="label-words__group">${check}Darauf achten, das ist gut</p>
  ${tags([['senza lattosio', 'ohne Laktose'], ['delattosato', 'Laktose entfernt']])}
  <p class="label-words__group">${alert}Das steckt drin</p>
  ${tags([['latte', 'Milch'], ['panna', 'Rahm'], ['siero di latte', 'Molke'], ['stagionato', 'gereift'], ['affumicato', 'geräuchert'], ['fermentato', 'fermentiert'], ['aceto', 'Essig'], ['vino', 'Wein']])}
  <p class="hint"><span lang="it">„può contenere tracce di“</span> heisst „kann Spuren enthalten von“.</p>
</details>`);
  main.querySelector('.label-words').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -80);
}

if (state === 'dishes') {
  for (const el of [...main.querySelectorAll('#kitchen-card, .eat__actions, label[for="kitchen-card-text"], #kitchen-card-text, .eat__hint, .notice')]) el.remove();
  const dish = (name, about, kind, text) => `
<li class="dish"><div class="dish__name" lang="it">${name}</div><div class="dish__about">${about}</div>
<div class="dish__estimate dish__estimate--${kind}">${kind === 'not' ? alert : svg('<circle cx="12" cy="12" r="9"></circle><path d="M12 8h.01"></path><path d="M11 12h1v4h1"></path>')}<span>${text}</span></div></li>`;
  offline.parentElement.querySelector('.eat-segments').insertAdjacentHTML('afterend', `
<div class="empty-state" style="margin-top: var(--space-6)"><p class="hint">Noch keine Speisekarte fotografiert.</p>
<button type="button" class="btn btn--secondary">${camera}Speisekarte fotografieren</button></div>
<section class="travel-dishes" aria-labelledby="travel-dishes-title">
  <h2 id="travel-dishes-title">Typisch in Italien</h2>
  <p class="hint">Rezepte sind in jeder Küche anders. Frag trotzdem nach.</p>
  <ul class="dish-list">
    ${dish('Risotto ai funghi', 'Risotto mit Pilzen', 'ask', 'Frag nach: Bouillon, Weisswein, Butter')}
    ${dish('Insalata caprese', 'Tomate, Mozzarella, Basilikum', 'ask', 'Frag nach: Mozzarella (Laktose), Essig')}
    ${dish('Pasta al pomodoro', 'Pasta mit Tomatensauce', 'ask', 'Frag nach: Tomate, Parmesan')}
    ${dish('Spaghetti alla carbonara', 'Spaghetti mit Ei, Speck und Käse', 'not', 'Eher nicht: Pecorino und Guanciale (gereift)')}
    ${dish('Vitello tonnato', 'Kalb mit Thunfischsauce', 'not', 'Eher nicht: Thunfisch aus der Dose, Sardellen')}
  </ul>
  <a href="#" class="btn btn--quiet">Alle 18 zeigen</a>
</section>`);
  main.querySelector('.eat-segments').scrollIntoView({ block: 'start' });
  window.scrollBy(0, -16);
}
})();
