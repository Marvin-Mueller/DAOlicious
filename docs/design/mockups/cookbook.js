// Mock-up of cookbook pages (docs/plans/cookbook-pages.md, plan docs/plans/cookbook-pages.md).
// Not shipped code: it rewrites a live recipe page in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), open a
// recipe at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are
// draft wording for the locale files, not code strings. Book, author and page are made up.
//   recipe   the source line in place of the "Original" button
//   draft    the "Aus einem Buch?" group as on the draft check page, opened, page read out
(() => {
const state = window.MOCK_STATE ?? 'recipe';
const book = { title: 'Gemüse aus dem Ofen', author: 'Lena Berg', page: '42' };
// The live "book" icon (Icon.razor), copied so the mock-up needs no server change.
const icon = '<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">'
  + '<path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z" /><path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3" /><path d="M9 7.5h6" /></svg>';

document.head.insertAdjacentHTML('beforeend', `
<style id="mock-cookbook">
  .recipe-book { display: flex; gap: var(--space-2); align-items: baseline; margin: 0; color: var(--color-text-2); font-size: var(--text-sm); }
  .recipe-book cite { font-style: normal; color: var(--color-text); }
  .book-fields { display: grid; gap: var(--space-3); padding-top: var(--space-2); }
  .book-fields__row { display: grid; grid-template-columns: 1fr 5.5rem; gap: var(--space-2); }
</style>`);

const actions = document.querySelector('.actions');
if (state === 'recipe') {
  actions?.querySelector('a[target="_blank"]')?.remove();
  actions?.insertAdjacentHTML('afterbegin',
    `<p class="recipe-book">${icon}<span>Aus <cite>«${book.title}»</cite> von ${book.author}, S. ${book.page}</span></p>`);
  actions?.scrollIntoView({ block: 'center' });
} else {
  const html = `
  <form class="form" onsubmit="return false">
    <details class="more" open>
      <summary>Aus einem Buch?</summary>
      <div class="book-fields">
        <div class="field">
          <label class="field__label" for="book-title">Buch</label>
          <input id="book-title" class="input" list="books" value="${book.title}" />
          <datalist id="books"><option value="${book.title}"></option><option value="Suppen für jeden Tag"></option></datalist>
        </div>
        <div class="book-fields__row">
          <div class="field">
            <label class="field__label" for="book-author">Autorin oder Autor</label>
            <input id="book-author" class="input" value="${book.author}" />
          </div>
          <div class="field">
            <label class="field__label" for="book-page">Seite</label>
            <input id="book-page" class="input" value="${book.page}" inputmode="numeric" aria-describedby="book-page-hint" />
          </div>
        </div>
        <p id="book-page-hint" class="field__hint">Seite von der Aufnahme gelesen, bitte prüfen.</p>
      </div>
    </details>
    <div class="actions"><button class="btn btn--primary" type="button">Rezept speichern</button></div>
  </form>`;
  const main = document.querySelector('main') ?? document.body;
  main.querySelector('article, .recipe')?.remove();
  main.insertAdjacentHTML('afterbegin', `<div class="page-header"><h1 class="page-title">Rezept prüfen</h1></div>${html}`);
}
})();
