// Mock-up of a cooking course path (ADR 0058, plan
// docs/plans/auto-2026-12-08-course-paths-design.md). Not shipped code: it rewrites the
// live article page in the browser so the mock-up uses the real tokens and components (the
// recipe rows are fetched from the live list). Render: start the app with demo data (skill
// check-ui), open `/wissen/dao` at 390 px and evaluate this file with Playwright
// (`await page.evaluate(src)`, it returns a promise), in light and dark. The UI texts are
// German on purpose: they are draft wording, not code strings. Names are made up.
(async () => {
const html = await (await fetch('/')).text();
const doc = new DOMParser().parseFromString(html, 'text/html');
const rows = [...doc.querySelectorAll('a.row')].slice(0, 2).map(a => `<li>${a.outerHTML}</li>`);
const icon = (paths) => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" focusable="false" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const check = icon('<path d="m5 12.5 4.5 4.5L19 7.5" />');
const chevron = icon('<path d="m9 6 6 6-6 6" />');
document.head.insertAdjacentHTML('beforeend', `
<style id="mock-course-paths">
  .steps-list { list-style: none; margin: var(--space-4) 0; padding: 0; display: grid; gap: var(--space-5); counter-reset: step; }
  .steps-list > li { display: grid; grid-template-columns: 2rem 1fr; gap: var(--space-2) var(--space-3); counter-increment: step; }
  .steps-list > li::before { content: counter(step); width: 2rem; height: 2rem; border-radius: 50%; display: grid; place-items: center; margin-top: 2px;
    background: var(--color-accent-soft, var(--color-overlay)); color: var(--color-accent); font-weight: 600; }
  .steps-list__why { margin: 4px 0 var(--space-2); }
  .steps-list__body { grid-column: 2; }
  .steps-list .list { margin: 0; }
  .path-progress { display: flex; align-items: center; gap: var(--space-2); color: var(--color-text-2); font-size: var(--text-sm); margin: 0; }
  .path-progress .icon { width: 18px; height: 18px; color: var(--color-accent); }
</style>`);
const article = document.querySelector('article.article');
article.querySelector('.page-title').textContent = 'Histaminarm kochen: die Grundlagen';
article.querySelector('.article__body').innerHTML = `
  <p>Fünf Schritte für den Anfang: zwei kurze Hintergründe und drei Gerichte aus euren eigenen Rezepten. Ein Kochkurs, kein Ernährungsplan.</p>
  <p class="path-progress">${check}Lena: 2 von 3 gekocht · Sam: 1 von 3 gekocht</p>
  <ol class="steps-list">
    <li><div class="steps-list__body"><p class="steps-list__why">Warum Histamin aus dem Essen zählt und was DAO damit zu tun hat.</p>
      <ul class="list"><li><a class="row row--compact" href="#"><span class="row__body"><span class="row__title">Was ist DAO?</span><span class="row__meta">2 Min. lesen</span></span>${chevron}</a></li></ul></div></li>
    <li><div class="steps-list__body"><p class="steps-list__why">Koche ein Hauptgericht, das für dich so passt, wie es ist.</p>
      <ul class="list">${rows[0] ?? ''}</ul>
      <p class="path-progress">${check}Lena: gekocht am 3. Dezember</p></div></li>
    <li><div class="steps-list__body"><p class="steps-list__why">Frisch, tiefgekühlt, Reste: was sich beim Lagern ändert.</p>
      <ul class="list"><li><a class="row row--compact" href="#"><span class="row__body"><span class="row__title">Frisch und Reste</span><span class="row__meta">2 Min. lesen</span></span>${chevron}</a></li></ul></div></li>
    <li><div class="steps-list__body"><p class="steps-list__why">Fisch oder Hackfleisch am Tag des Einkaufs kochen.</p>
      <div class="notice notice--info" role="status"><div class="notice__body"><strong class="notice__title">Noch kein passendes Rezept</strong><span>Importiere eins, zum Beispiel ein Fischgericht.</span></div></div></div></li>
    <li><div class="steps-list__body"><p class="steps-list__why">Ein Gericht mit markiertem Ersatz: so funktioniert „Mit Anpassung“.</p>
      <ul class="list">${rows[1] ?? ''}</ul></div></li>
  </ol>`;
article.querySelector('.article__sources')?.remove();
return 'ok';
})();
