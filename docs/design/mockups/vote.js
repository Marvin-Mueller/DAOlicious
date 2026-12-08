// Mock-up of the vote on tonight's dish (ADR 0050, plan docs/plans/auto-2026-12-08-vote-design.md).
// Not shipped code: it rewrites the live recipe list in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), open
// `/` at 390 px, set `window.MOCK_STATE` and evaluate this file, e.g. with Playwright
// `page.evaluate(...)`, in light and dark. The UI texts are German on purpose: they are
// draft wording for the locale files, not code strings. Names and recipes are made up.
//   start    "Today" card offers "Gemeinsam wählen" (no dinner planned, party of three)
//   open     ballot: three candidates, "Wer wählt?" chips, one of three has voted
//   voted    this device voted, "Jetzt entscheiden" and "Link teilen"
//   decided  winner in the plan, who picked what
(() => {
const state = window.MOCK_STATE ?? 'open';
const style = `
<style id="mock-vote">
  .vote { display: grid; gap: var(--space-2); }
  .vote__lead { margin: 0; font-size: var(--text-sm); color: var(--color-text-2); }
  .vote__who { display: flex; flex-wrap: wrap; align-items: center; gap: var(--space-2); }
  .vote__who-label { font-size: var(--text-sm); color: var(--color-text-2); }
  .vote__list { margin: 0; }
  .vote__row { display: grid; grid-template-columns: 1fr auto; align-items: center; gap: var(--space-2); min-height: var(--tap-min); padding: var(--space-2) 0; border-top: 1px solid var(--color-line); }
  .vote__row:first-child { border-top: 0; }
  .vote__row .row__title { display: block; }
  .vote__pick[aria-pressed="true"] { background: var(--color-accent); color: var(--color-on-accent); border-color: transparent; }
  /* Chips on the soft card: the chosen one gets the surface and an accent outline, else it vanishes into the card. */
  .today-card .chip[aria-pressed="true"] { background: var(--color-surface); border-color: var(--color-accent); }
  .vote__count { font-size: var(--text-sm); color: var(--color-text-2); font-variant-numeric: tabular-nums; }
  .vote__foot { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: var(--space-2); }
  .vote__status { margin: 0; font-size: var(--text-sm); color: var(--color-text-2); }
  .vote__actions { display: flex; flex-wrap: wrap; gap: var(--space-2); }
  .vote__voters { display: block; font-size: var(--text-sm); color: var(--color-text-2); }
</style>`;
document.head.insertAdjacentHTML('beforeend', style);

// A party of three in "Today for" (the demo household has one person).
const chips = document.querySelector('.audience__chips');
if (chips) {
  chips.innerHTML = ['Lena', 'Tom', 'Mia'].map(n =>
    `<button type="button" class="chip" aria-pressed="true">${n}</button>`).join('');
}

const verdict = (kind, text) =>
  `<span class="verdict verdict--${kind}"><span class="verdict__dot" aria-hidden="true"></span>${text}</span>`;
const candidates = [
  { title: 'Pochiertes Hähnchen mit Basmatireis', v: verdict('ok', 'Passt'), time: '35 Min.', votes: 'Lena, Mia' },
  { title: 'Kartoffelstock mit Sahne', v: verdict('warn', 'Mit Anpassung'), time: '35 Min.', votes: 'Tom' },
  { title: 'Pasta mit Zucchini und Crème fraîche', v: verdict('warn', 'Mit Anpassung'), time: '25 Min.', votes: '' },
];

const head = `
<div class="today-card__head">
  <h2 id="today-card-heading" class="today-card__title">Heute</h2>
  <a href="/woche" class="today-card__more">Wochenplan</a>
</div>`;

let body = '';
if (state === 'start') {
  body = `
<p class="today-card__none">Heute Abend ist noch nichts geplant.</p>
<div class="vote__actions"><button type="button" class="btn btn--secondary">Gemeinsam wählen</button></div>`;
}

if (state === 'open' || state === 'voted') {
  const mine = state === 'voted' ? 0 : -1;
  const rows = candidates.map((c, i) => `
<li class="vote__row">
  <span><span class="row__title">${c.title}</span><span class="row__meta">${c.v}<span class="row__time">${c.time}</span></span></span>
  <button type="button" class="btn btn--secondary vote__pick" aria-pressed="${i === mine}">${i === mine ? 'Gewählt' : 'Wählen'}<span class="visually-hidden">: ${c.title}</span></button>
</li>`).join('');
  const voted = state === 'voted' ? 'Lena und Tom haben gewählt, Mia noch nicht.' : 'Tom hat gewählt, Lena und Mia noch nicht.';
  body = `
<div class="vote">
  <p class="vote__lead">Abendessen für Lena, Tom und Mia. Die Stimmen bleiben bis zum Schluss verdeckt.</p>
  <div class="vote__who" role="group" aria-label="Wer wählt?">
    <span class="vote__who-label">Wer wählt?</span>
    <button type="button" class="chip" aria-pressed="true">Lena</button>
    <button type="button" class="chip" aria-pressed="false">Mia</button>
  </div>
  <ul class="list vote__list">${rows}</ul>
  <div class="vote__foot">
    <p class="vote__status" role="status">${voted}</p>
    <div class="vote__actions">
      ${state === 'voted' ? '<button type="button" class="btn btn--primary">Jetzt entscheiden</button>' : ''}
      <button type="button" class="btn btn--quiet">Link teilen</button>
    </div>
  </div>
</div>`;
}

if (state === 'decided') {
  const rows = candidates.map((c, i) => `
<li class="vote__row">
  <span><span class="row__title">${c.title}</span>
  <span class="vote__voters">${c.votes ? `${c.votes.split(',').length} ${c.votes.includes(',') ? 'Stimmen' : 'Stimme'}: ${c.votes}` : 'Keine Stimme'}</span></span>
</li>`).join('');
  body = `
<ul class="list today-card__list">
  <li><a href="#" class="today-card__meal">
    <span class="plan-meal__slot">Abendessen</span>
    <span class="plan-meal__title row__title">Pochiertes Hähnchen mit Basmatireis</span>
    <span class="row__meta">${verdict('ok', 'Passt')}<span class="row__time">Lena, Tom und Mia</span></span>
  </a></li>
</ul>
<details class="vote">
  <summary class="vote__lead">Gewählt mit 2 von 3 Stimmen, steht im Wochenplan.</summary>
  <ul class="list vote__list">${rows}</ul>
</details>`;
}

const card = `<section class="today-card" aria-labelledby="today-card-heading">${head}${body}</section>`;
document.querySelector('.today-card')?.remove();
document.querySelector('.audience').insertAdjacentHTML('afterend', card);
if (state === 'decided') document.querySelector('.today-card details').open = true;
window.scrollTo(0, 0);
})();
