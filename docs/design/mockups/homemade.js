// Mock-up of "Selbst gemacht" (docs/plans/base-recipes-fit.md): a household recipe such as
// "Unsere Gemüsebouillon" stands for an ingredient, and recipe lines with that ingredient take
// its stored rating. Not shipped code: it rewrites the live recipe page in the browser so the
// mock-up uses the real tokens and components. Render: start the app with demo data (skill
// check-ui), open `/recipe/yellow-kartoffelgratin?fassung=original` at 390 px, set
// `window.MOCK_STATE` and evaluate this file, e.g. with Playwright `page.evaluate(...)`, in light
// and dark. The UI texts are German on purpose: they are draft wording for the locale files.
//   swap  before: a bought stock line is "Mit Anpassung" (yeast extract); its substitute sheet
//         offers the household's own stock first, under "Selbst gemacht"
//   line  after: the line takes the own recipe's rating, a quiet link names it, "Why?" stays honest
//   mark  the own recipe's page: "Selbst gemacht für …" sheet that says what it stands for
(() => {
const state = window.MOCK_STATE ?? 'line';
const list = document.querySelector('.list.ingredients');
if (!list) { return 'no ingredients: open a recipe page'; }

const arrow = '<svg class="icon ingredients__arrow" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="m9 6 6 6-6 6"></path></svg>';

function sheet(id, title, body) {
  document.body.insertAdjacentHTML('beforeend', `
    <div id="${id}" popover class="sheet swap-sheet" aria-labelledby="${id}-title">
      <div class="sheet__head">
        <h2 id="${id}-title" class="sheet__title">${title}</h2>
        <button type="button" class="btn btn--quiet" popovertarget="${id}" popovertargetaction="hide">Fertig</button>
      </div>${body}
    </div>`);
  document.getElementById(id).showPopover();
}

if (state === 'mark') {
  document.querySelector('.recipe__title').textContent = 'Unsere Gemüsebouillon';
  document.querySelector('.portions__summary').firstChild.textContent = 'Rezept: 1,5 Liter ';
  list.innerHTML = ['2 Rüebli', '1 Lauch', '¼ Sellerie', '1 Zwiebel', '1 TL Salz', '1,5 l Wasser']
    .map(t => `<li class="ingredients__item"><label class="check"><span>${t}</span></label></li>`).join('');
  sheet('mock-homemade', 'Selbst gemacht für …', `
    <p class="hint">Steht in einem Rezept diese Zutat, zählt bei euch, was in diesem Rezept steckt, statt der gekauften.</p>
    <div class="chip-choices" role="group" aria-label="Zutat">
      <label class="chip"><input type="checkbox" class="visually-hidden" checked> Gemüsebouillon</label>
      <label class="chip"><input type="checkbox" class="visually-hidden"> Bouillon</label>
    </div>
    <p class="hint">Kommt in 9 eurer Rezepte vor; 4 davon passen dann ohne Anpassung.</p>
    <button type="button" class="btn btn--primary btn--block">Als selbst gemacht nutzen</button>`);
  return 'ok';
}

// A stock line after the cream, as in a soup or a gratin made with stock.
const stock = document.createElement('li');
list.children[1].after(stock);

if (state === 'swap') {
  stock.className = 'ingredients__item ingredients__item--warn';
  stock.innerHTML = `<label class="check ingredients__line"><span class="ingredients__dot" aria-hidden="true"></span>
    <span>100 ml Gemüsebouillon <span class="ingredients__action">${arrow}Bouillon ohne Hefeextrakt</span></span></label>`;
  sheet('mock-swap', 'Bouillon ohne Hefeextrakt statt Gemüsebouillon', `
    <dl class="facts"><dt>Menge</dt><dd>gleiche Menge</dd><dt>Bringt mit</dt><dd>nichts, was euch stört</dd></dl>
    <h3 class="swap-sheet__group">Selbst gemacht</h3>
    <ul class="swap-sheet__others">
      <li><span class="swap-sheet__name">Unsere Gemüsebouillon <span class="why__detail">Rezept: 1,5 Liter</span></span>
        <span class="swap-sheet__fit">passt für alle</span></li>
    </ul>
    <button type="button" class="btn btn--secondary btn--block">Bei uns immer selbst gemacht</button>
    <h3 class="swap-sheet__group">Andere Möglichkeiten</h3>
    <ul class="swap-sheet__others"><li><span class="swap-sheet__name">Wasser mit Kräutern</span><span class="swap-sheet__fit">kaum anders</span></li></ul>`);
  return 'ok';
}

// line: the stock takes the own recipe's rating (Green here); a quiet link opens it.
stock.className = 'ingredients__item';
stock.innerHTML = `<label class="check"><span>100 ml Gemüsebouillon
  <a class="ingredients__action" href="#" style="color: var(--color-accent); font-weight: 500">${arrow}Selbst gemacht: Unsere Gemüsebouillon</a></span></label>`;
return 'ok';
})();
