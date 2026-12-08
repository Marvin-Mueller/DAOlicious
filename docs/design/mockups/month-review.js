// Mock-up of the monthly review (ADR 0052, plan docs/plans/auto-2026-12-08-month-review-design.md).
// Not shipped code: it rewrites the live diary page in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), open
// `/tagebuch` at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with
// Playwright `page.evaluate(...)`, in light and dark. The UI texts are German on purpose:
// they are draft wording for the locale files, not code strings. Names and numbers are made up.
//   card    "Dein November" card above the timeline (first days of December)
//   share   share sheet with what the image carries (no complaints, no "nicht vertragen")
//   empty   a month with nothing stored
(() => {
const state = window.MOCK_STATE ?? 'card';
const style = `
<style id="mock-month">
  .month-card { display: grid; gap: var(--space-3); margin: var(--space-3) 0 var(--space-4); padding: var(--space-3); border-radius: var(--radius-lg); background: var(--color-surface); border: 1px solid var(--color-line); }
  .month-card__head { display: flex; align-items: center; justify-content: space-between; gap: var(--space-2); }
  .month-card__title { margin: 0; font-size: var(--text-lg); }
  .month-card__nav { display: flex; gap: var(--space-1); }
  .month-card__numbers { display: grid; grid-template-columns: repeat(3, 1fr); gap: var(--space-2); margin: 0; }
  .month-card__numbers div { display: grid; gap: 2px; }
  .month-card__numbers dt { order: 2; font-size: var(--text-sm); color: var(--color-text-2); }
  .month-card__numbers dd { order: 1; margin: 0; font-size: var(--text-2xl); font-variant-numeric: tabular-nums; }
  .month-card__group { display: grid; gap: var(--space-1); }
  .month-card__group h3 { margin: 0; font-size: var(--text-sm); color: var(--color-text-2); font-weight: var(--weight-medium); }
  .month-card__group p { margin: 0; }
  .month-card__source { margin: 0; font-size: var(--text-xs); color: var(--color-text-2); }
  .month-card__actions { display: flex; flex-wrap: wrap; gap: var(--space-2); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

const arrows = `
<div class="month-card__nav">
  <a href="#" class="icon-btn" aria-label="Oktober"><svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="m15 6-6 6 6 6"/></svg></a>
  <a href="#" class="icon-btn" aria-label="Dezember"><svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round"><path d="m9 6 6 6-6 6"/></svg></a>
</div>`;

let card;
if (state === 'empty') {
  card = `
<section class="month-card" aria-labelledby="month-title">
  <div class="month-card__head"><h2 id="month-title" class="month-card__title">Dein Oktober</h2>${arrows}</div>
  <p class="hint">Für Oktober ist nichts gespeichert. Gekochtes aus dem Wochenplan, Tagebucheinträge und „Vertragen?“ zählen hier mit.</p>
</section>`;
} else {
  card = `
<section class="month-card" aria-labelledby="month-title" data-card-image="month-card">
  <div class="month-card__head"><h2 id="month-title" class="month-card__title">Dein November</h2>${arrows}</div>
  <dl class="month-card__numbers">
    <div><dt>gekocht</dt><dd>18</dd></div>
    <div><dt>neu ausprobiert</dt><dd>5</dd></div>
    <div><dt>neue Favoriten</dt><dd>2</dd></div>
  </dl>
  <div class="month-card__group">
    <h3>Vertragen (4)</h3>
    <p>Pochiertes Hähnchen mit Basmatireis, Kartoffelstock mit Sahne, Ofengemüse, Hirsebrei</p>
  </div>
  <div class="month-card__group">
    <h3>Nicht vertragen (1)</h3>
    <p>Pasta mit Zucchini und Crème fraîche</p>
  </div>
  <div class="month-card__group">
    <h3>Im Tagebuch</h3>
    <p>41 Mahlzeiten, davon 22 aus deinen Rezepten · 3 Beschwerden</p>
  </div>
  <p class="month-card__source">„Gekocht“ zählt Gerichte aus dem Wochenplan, bei denen du mitgegessen hast.</p>
  <div class="month-card__actions">
    <button type="button" class="btn btn--secondary" popovertarget="month-share">Teilen</button>
  </div>
</section>
<div id="month-share" popover class="sheet" aria-labelledby="month-share-title">
  <div class="sheet__head">
    <h2 id="month-share-title" class="sheet__title">Monat teilen</h2>
    <button type="button" class="btn btn--quiet" popovertarget="month-share" popovertargetaction="hide">Fertig</button>
  </div>
  <p class="hint">Das Bild zeigt Gekochtes, Neues, Favoriten und was du vertragen hast. Beschwerden und „Nicht vertragen“ bleiben auf deinem Handy.</p>
  <div class="sheet__actions">
    <button type="button" class="btn btn--primary">Als Bild teilen</button>
  </div>
</div>`;
}

const anchor = document.querySelector('.diary__actions');
anchor.insertAdjacentHTML('afterend', card);
if (state === 'share') document.getElementById('month-share').showPopover();
document.querySelector('.month-card').scrollIntoView({ block: 'start' });
window.scrollBy(0, -80);
})();
