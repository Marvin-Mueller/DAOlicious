// Mock-up of small ingredient icons (docs/features/ingredient-icons.md, wish 51a): a drawn line
// icon between the amount column and the name, so a line is found by its shape while cooking.
// Not shipped code: it rewrites the live page in the browser so the mock-up uses the real tokens
// and components. Render: start the app with demo data (skill check-ui), open
// `/recipe/yellow-pasta-cremefraiche` or `/recipe/yellow-kartoffelgratin` (state recipe) or
// `/recipe/yellow-kartoffelgratin/cook` (state cook) at 390 px, set `window.MOCK_STATE` and
// evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light and dark. State sheet
// (any page) replaces the content with all drafted icons at 20 and 40 px, to judge the drawing.
//   recipe  the recipe page's ingredient list with icons
//   cook    the cooking mode's prepare screen ("Bereitstellen") with icons
//   sheet   contact sheet of the drafted icons
// The drawings are drafts on the 24 grid of <Icon> (stroke 1.5 at 20 px, currentColor, no fill).
(() => {
const state = window.MOCK_STATE ?? 'recipe';
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-ingredient-icons">
  .amount-line { grid-template-columns: minmax(4.75em, max-content) 1.25em minmax(0, 1fr); }
  /* On the name's first line, also when a note follows below it. */
  .amount-line__icon { align-self: start; margin-top: calc((1lh - 1.25em) / 2); width: 1.25em; height: 1.25em; color: var(--color-text-2); }
  .amount-line__icon svg { display: block; width: 100%; height: 100%; }
  .shop-item--done .amount-line__icon { opacity: 0.5; }
  @media print { .amount-line__icon { display: none; } }
  .mock-sheet { display: grid; grid-template-columns: repeat(4, 1fr); gap: var(--space-4); padding: var(--space-4); }
  .mock-sheet figure { margin: 0; display: grid; justify-items: center; gap: var(--space-1); color: var(--color-text-2); }
  .mock-sheet figcaption { font-size: var(--text-xs); color: var(--color-text-2); }
  .mock-sheet .big { width: 40px; height: 40px; color: var(--color-text); }
</style>`);

const svg = (paths, cls = '') => `<svg class="${cls}" viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;

// Draft drawings, keyed by icon id. Stems (German, as departments.json) pick the icon; the head
// of a compound decides, so "Kirschtomaten" is a tomato and "Tomatenmark" is not (no stem).
const icons = {
  garlic: '<path d="M12 4.5c0 2-1.5 3-3.5 4.5S5 12.5 5 15.5C5 19 8 21 12 21s7-2 7-5.5c0-2.5-1.5-5-3.5-6.5S12 6.5 12 4.5z"/><path d="M12 4.5V3"/><path d="M12 9c-1.6 2.2-2.2 6-1.6 11.8M12 9c1.6 2.2 2.2 6 1.6 11.8"/>',
  potato: '<path d="M6.2 8.2C7.8 5 12.2 4 15.6 5.4s4.6 4.8 3.6 8.8-4.4 6.6-8.4 6.2S4.3 16.6 4.6 13c.1-1.8.7-3.4 1.6-4.8z"/><path d="M10 9.5h.01M15 12.5h.01M10.5 15.5h.01"/>',
  butter: '<path d="M3.5 12.5 7 9h13.5L17 12.5z"/><path d="M3.5 12.5V17h13.5v-4.5M17 17l3.5-3.5V9"/><path d="M9 9V7.5h9V9"/>',
  cheese: '<path d="M3 11.5 15 6l6 5.5V18H3z"/><path d="M3 11.5h18"/><circle cx="8" cy="15" r="1.2"/><circle cx="15.5" cy="14.5" r="1"/>',
  cream: '<path d="M7 9.5 9 6h6l2 3.5V20a1 1 0 0 1-1 1H8a1 1 0 0 1-1-1z"/><path d="M7 9.5h10M9 6V3.5h4.5V6"/><path d="M10 14h4"/>',
  'sour-cream': '<path d="M5.5 10h13l-1.3 9a1.6 1.6 0 0 1-1.6 1.4H8.4a1.6 1.6 0 0 1-1.6-1.4z"/><path d="M4.5 7.5h15V10h-15z"/><path d="M9.5 14.5h5"/>',
  zucchini: '<path d="M3.5 17c0-1.6 1-2.8 2.6-4.1l8.8-7.4c1.7-1.4 3.7-1.8 4.7-.8s.5 3-1 4.6l-7.4 8.8c-1.3 1.5-2.5 2.4-4.2 2.4A3.5 3.5 0 0 1 3.5 17z"/><path d="m19.6 4.7 1.4-1.4"/><path d="M8.5 14.5l2-1.8"/>',
  pasta: '<path d="M12 12 4.5 7.5v9zM12 12l7.5-4.5v9z"/><path d="M10.8 10.2h2.4v3.6h-2.4z"/><path d="M6.5 10.5v3M17.5 10.5v3"/>',
  oil: '<path d="M10 3h4v3l2 3v11a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1V9l2-3z"/><path d="M8 12.5h8"/><path d="M12 15c-.8 1-1.2 1.7-1.2 2.3a1.2 1.2 0 0 0 2.4 0c0-.6-.4-1.3-1.2-2.3z"/>',
  salt: '<path d="M8 10.5a4 4 0 0 1 8 0V19a2 2 0 0 1-2 2h-4a2 2 0 0 1-2-2z"/><path d="M8 13h8"/><path d="M11 8.5h.01M13 8.5h.01M12 7h.01"/>',
  pepper: '<path d="M9 9h6l1 11a1 1 0 0 1-1 1H9a1 1 0 0 1-1-1z"/><path d="M10 9V6.5h4V9"/><path d="M11.2 6.5 12 3l.8 3.5"/><path d="M8.5 14h7"/>',
  egg: '<path d="M12 3c3.5 0 6.5 6 6.5 10.5S15.6 21 12 21s-6.5-3-6.5-7.5S8.5 3 12 3z"/>',
  tomato: '<path d="M12 7.5c4.5 0 8 2.6 8 6.4s-3.5 6.6-8 6.6-8-2.8-8-6.6S7.5 7.5 12 7.5z"/><path d="M12 7.5 10 4.5M12 7.5l2-3M12 7.5 8.5 8.2M12 7.5l3.5.7"/>',
  onion: '<path d="M12 4.5c0 2.5 7 4.8 7 9.8a7 7 0 0 1-14 0c0-5 7-7.3 7-9.8z"/><path d="M12 4.5V3"/><path d="M12 8.5c-2 2-3 4-3 7.5M12 8.5c2 2 3 4 3 7.5"/>',
  chicken: '<path d="M13.5 4.2c3.2-1.1 6.4 1.6 5.6 5-.6 2.6-3.1 4-5.6 3.6l-4 4"/><path d="M13.5 4.2c-2.6.9-3.9 3.4-3.3 5.9l-4 4"/><path d="M6.2 14.1a1.8 1.8 0 1 0-2.4 2.4 1.8 1.8 0 1 0 2.4 2.4"/><path d="M9.5 16.8 7.8 18.5"/>',
  rice: '<path d="M3.5 12.5h17a8.5 8.5 0 0 1-17 0z"/><path d="M8 9.5 9 8.5M12 8.5V7M16 9.5l-1-1M10 10.5h.5M14 10.5h.5"/>',
  honey: '<path d="M7 9h10v10a2 2 0 0 1-2 2H9a2 2 0 0 1-2-2z"/><path d="M6.5 6.5h11V9h-11z"/><path d="M10 13.5l2-1.2 2 1.2v2.3l-2 1.2-2-1.2z"/>',
  lemon: '<path d="M4.5 13.5c0-4.5 3.5-8 7.5-8s7.5 3.5 7.5 8-3.5 6.5-7.5 6.5-7.5-2-7.5-6.5z"/><path d="M19.5 13.5 21 12.5M4.5 13.5 3 12.5"/>',
  carrot: '<path d="M15.5 8.5 5 19.5c-.5.5-1.3-.3-.8-.8L14.7 8.2"/><path d="M15.5 8.5c1.8 1.8 1.2 4.8-1 6.2L8 18"/><path d="M15.5 8.5 19 5M16.5 7.5l3.5-.5M15 7l.5-3.5"/>',
  can: '<path d="M6 6.5v11c0 1.4 2.7 2.5 6 2.5s6-1.1 6-2.5v-11"/><ellipse cx="12" cy="6.5" rx="6" ry="2.5"/><path d="M6 10.5c0 1.4 2.7 2.5 6 2.5s6-1.1 6-2.5"/>',
  herb: '<path d="M12 21V8"/><path d="M12 12c-3 0-5-2-5-5 3 0 5 2 5 5zM12 15c3 0 5-2 5-5-3 0-5 2-5 5zM12 8c-1.5-1-2-2.5-1.5-4.5 1.5.5 2 2 1.5 4.5z"/>',
};
const stems = [
  ['knoblauch', 'garlic'], ['kartoffel', 'potato'], ['butter', 'butter'], ['gouda', 'cheese'],
  ['käse', 'cheese'], ['parmesan', 'cheese'], ['sahne', 'cream'], ['rahm', 'cream'],
  ['crème fraîche', 'sour-cream'], ['zucchini', 'zucchini'], ['teigwaren', 'pasta'],
  ['nudeln', 'pasta'], ['pflanzenöl', 'oil'], ['olivenöl', 'oil'], ['öl', 'oil'], ['salz', 'salt'], ['pfeffer', 'pepper'], ['eier', 'egg'],
  ['ei', 'egg'], ['tomaten', 'tomato'], ['zwiebel', 'onion'], ['hähnchen', 'chicken'],
  ['reis', 'rice'], ['kokosmilch', 'can'], ['honig', 'honey'], ['zitrone', 'lemon'], ['karotte', 'carrot'],
  ['rüebli', 'carrot'], ['petersilie', 'herb'], ['basilikum', 'herb'],
];
const iconFor = (name) => {
  const words = name.toLowerCase().replace(/\(.*?\)/g, '').split(/[\s,]+/);
  for (const [stem, id] of stems) {
    if (stem.includes(' ') ? name.toLowerCase().includes(stem) : words.some(w => w === stem || (stem.length > 2 && (w.startsWith(stem) || w.endsWith(stem))))) {
      return id;
    }
  }
  return null;
};

if (state === 'sheet') {
  const main = document.querySelector('main') ?? document.body;
  main.innerHTML = `<div class="mock-sheet">${Object.entries(icons).map(([id, p]) =>
    `<figure>${svg(p, 'big')}${svg(p)}<figcaption>${id}</figcaption></figure>`).join('')}</div>`;
  window.scrollTo(0, 0);
  return 'ok';
}

let n = 0;
for (const line of document.querySelectorAll('.amount-line')) {
  // Only the name itself: the "statt …" note names the original, which is not on the table.
  // Shipped, the icon comes from the line's stamped field, the substitute's own for a swapped line.
  const nameEl = line.querySelector('.amount-line__name')?.cloneNode(true);
  nameEl?.querySelectorAll('.adapted__was, .shop-item__note, .ingredients__action').forEach(e => e.remove());
  const name = nameEl?.textContent ?? '';
  const id = iconFor(name);
  line.querySelector('.amount-line__name').insertAdjacentHTML('beforebegin',
    `<span class="amount-line__icon">${id ? svg(icons[id]) : ''}</span>`);
  if (id) { n++; }
}
if (!n) { return 'no ingredient lines: open a demo recipe or its cooking mode'; }
const list = state === 'cook' ? document.querySelector('.amount-line') : document.querySelector('.ingredients');
list?.scrollIntoView({ block: 'start' });
window.scrollBy(0, -80);
return `ok, ${n} icons`;
})();
