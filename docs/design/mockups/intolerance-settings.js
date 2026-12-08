// Mock-up of the person page with the trait picker (ADR 0029, plan
// docs/plans/auto-2026-12-08-intolerance-settings-fit.md). Not shipped code: it rewrites the
// live person page in the browser so the mock-up uses the real tokens and components.
// Render: start the app with demo data (skill check-ui), open /profile/person/standard at
// 390 px, set `window.MOCK_OPEN = true|false` (picker open or closed) and evaluate this file,
// e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are German
// on purpose: they are draft wording for the locale files, not code strings.
(() => {
const check = '<svg class="icon chip__check" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5"></path></svg>';
const chev = '<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="m6 9 6 6 6-6"></path></svg>';
const search = '<svg class="icon search__icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><circle cx="10.5" cy="10.5" r="6.5"></circle><path d="m15.5 15.5 4.5 4.5"></path></svg>';
const chip = (name, on) => `<label class="chip"><input type="checkbox" class="visually-hidden" ${on ? 'checked' : ''}/>${check}${name}</label>`;
const chips = (list) => `<div class="chip-choices">${list.map(([n, o]) => chip(n, o)).join('')}</div>`;
const seg = (name, items, sel) => `<div class="segmented segmented--fill segmented--radio">${items.map((t, i) => `<label class="segmented__item"><input type="radio" name="${name}" class="visually-hidden" ${i === sel ? 'checked' : ''}/>${t}</label>`).join('')}</div>`;
const option = (trait, sel, hint) => `<div class="mock-opt"><div class="mock-opt__head"><span class="mock-opt__name">${trait}</span>${hint ? `<span class="toggle__hint">${hint}</span>` : ''}</div>${seg('o-' + trait, ['Meiden', 'Wenig geht'], sel)}</div>`;
const open = window.MOCK_OPEN;
const group = (title, body) => `<div class="mock-group"><h3 class="mock-group__title">${title}</h3>${body}</div>`;
const picker = `
<details class="more" ${open ? 'open' : ''}>
  <summary class="more__summary">Alle 41 durchsuchen${chev}</summary>
  <label class="search mock-search">${search}<input type="search" class="input search__input" placeholder="z. B. Sellerie, Nachtschatten"/></label>
  ${group('Allergene (EU)', chips([['Gluten', 0], ['Milcheiweiß', 0], ['Ei', 0], ['Erdnüsse', 0], ['Soja', 0], ['Fisch', 0], ['Krebstiere', 0], ['Weichtiere', 0], ['Sesam', 0], ['Sellerie', 0], ['Senf', 0], ['Lupine', 0], ['Sulfite', 0]])
    + `<div class="mock-family">${chips([['Nüsse (alle)', 0]])}<div class="mock-family__sub">${chips([['Mandel', 0], ['Haselnuss', 1], ['Walnuss', 0], ['Cashew', 0], ['Pekannuss', 0], ['Paranuss', 0], ['Pistazie', 0], ['Macadamia', 0]])}</div></div>`)}
  ${group('Zucker und FODMAP', `<div class="chip-choices">${chip('Low FODMAP: alle sechs', 0)}</div><p class="hint mock-preset-hint">Wählt die sechs Gruppen, einzeln wieder abwählbar. Für diagnostiziertes Reizdarmsyndrom.</p>` + chips([['Fruktose', 1], ['Sorbit', 1], ['Fruktane', 0], ['GOS', 0], ['Mannit', 0]]))}
  ${group('Pflanzenfamilien', chips([['Nachtschatten', 0], ['Hülsenfrüchte', 0]]))}
  ${group('Weiteres', chips([['Schweinefleisch', 0], ['Alkohol', 0], ['Salicylate', 0], ['Nickel', 0]]))}
</details>`;
const html = `
<fieldset class="group__set mock-traits">
  <legend class="group__legend">Allergien und mehr</legend>
  <p class="hint">Was die Person nicht essen soll. Antippen zum Auswählen.</p>
  ${chips([['Fruktose', 1], ['Sorbit', 1], ['Haselnuss', 1]])}
  <p class="mock-sub">Häufig</p>
  ${chips([['Gluten', 0], ['Milcheiweiß', 0], ['Ei', 0], ['Nüsse', 0], ['Erdnüsse', 0], ['Soja', 0]])}
  ${picker}
  <div class="mock-opts">
    <p class="mock-sub">Wie streng?</p>
    ${option('Fruktose', 1, 'Ein Löffel Honig im Dressing zählt dann nicht.')}
    ${option('Sorbit', 0, '')}
    <p class="hint">Getestet in der Wiedereinführung? Das Ergebnis steht dann hier.</p>
  </div>
</fieldset>`;
const sets = [...document.querySelectorAll('form.person-form fieldset.group__set')];
const allergies = sets.find(f => f.querySelector('legend')?.textContent.includes('Allergien'));
const own = sets.find(f => f.querySelector('legend')?.textContent.includes('Eigene'));
const intol = sets.find(f => f.querySelector('legend')?.textContent.includes('Unverträglich'));
allergies.outerHTML = '<div id="mock-anchor"></div>';
const anchor = document.getElementById('mock-anchor');
intol.insertAdjacentHTML('afterend', html);
anchor.remove();
// own experience after the picker: it refines everything above
const traits = document.querySelector('.mock-traits');
traits.after(own);
const st = document.createElement('style');
st.textContent = `
.mock-sub{font-size:var(--text-xs);color:var(--color-text-2);margin:var(--space-4) 0 var(--space-2);font-weight:var(--weight-medium)}
.mock-traits .chip-choices + .mock-sub{margin-top:var(--space-4)}
.mock-search{display:flex;margin:var(--space-3) 0 var(--space-2)}
.mock-group{margin-top:var(--space-5)}
.mock-group__title{font-size:var(--text-sm);font-weight:var(--weight-strong);margin:0 0 var(--space-2)}
.mock-family{margin-top:var(--space-2)}
.mock-family__sub{margin:var(--space-2) 0 0 var(--space-4);padding-left:var(--space-3);border-left:2px solid var(--color-line)}
.mock-preset-hint{margin:var(--space-1) 0 var(--space-3)}
.mock-opts{margin-top:var(--space-5);border-top:1px solid var(--color-line);padding-top:var(--space-1)}
.mock-opt{display:grid;gap:var(--space-2);padding:var(--space-3) 0;border-bottom:1px solid var(--color-line)}
.mock-opt__head{display:flex;flex-direction:column}
.mock-opt__name{font-weight:var(--weight-medium)}
`;
document.head.append(st);
})();
