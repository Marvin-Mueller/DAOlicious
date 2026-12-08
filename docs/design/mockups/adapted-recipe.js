// Mock-up of the recipe page with the "Original · Adapted" switch (ADR 0034, plan
// docs/plans/auto-2026-12-08-rewrite-design.md). Not shipped code: it rewrites the live
// recipe page in the browser so the mock-up uses the real tokens and components.
// Render: start the app with demo data (skill check-ui), open /recipe/yellow-kartoffelgratin
// at 390 px, set `window.MOCK_STATE = 'original' | 'adapted' | 'review'` and evaluate this
// file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are German
// on purpose: they are draft wording for the locale files, not code strings.
//   adapted  deterministic variant (15b): amounts and step names follow the substitutes
//   review   ingest-written variant (15c) shown once for review before it is used
(() => {
const state = window.MOCK_STATE ?? 'adapted';
const adapted = state !== 'original';
const party = 'Standard';

const seg = `
<div class="adapt" data-tour="recipe-adapt">
  <div class="segmented segmented--fill segmented--radio adapt__switch" role="radiogroup" aria-label="Fassung">
    <label class="segmented__item"><input type="radio" name="fassung" class="visually-hidden" ${adapted ? '' : 'checked'}/>Original</label>
    <label class="segmented__item"><input type="radio" name="fassung" class="visually-hidden" ${adapted ? 'checked' : ''}/>Angepasst</label>
  </div>
  ${adapted ? `<p class="hint adapt__summary">Für ${party}: ${state === 'review' ? '1 Zutat ersetzt, 1 dazu, 2 Schritte angepasst' : '1 Zutat ersetzt, 1 Schritt angepasst'}.</p>` : ''}
</div>`;

const review = `
<aside class="news-hint adapt-review" aria-labelledby="adapt-review-title">
  <div class="news-hint__body">
    <p id="adapt-review-title" class="news-hint__title">Neue angepasste Fassung: einmal prüfen</p>
    <p class="news-hint__meta">Hafersahne dickt beim Backen weniger ein als Sahne. Die Fassung backt deshalb 5 Minuten länger und gibt einen Löffel Stärke dazu. Alle Änderungen sind unten markiert.</p>
  </div>
  <div class="news-hint__actions adapt-review__actions">
    <button type="button" class="btn btn--primary">Passt so</button>
    <button type="button" class="btn btn--secondary">Beim Original bleiben</button>
  </div>
</aside>`;

const audience = document.querySelector('.audience');
audience.insertAdjacentHTML('afterend', seg);
if (state === 'review') {
  document.querySelector('.adapt').insertAdjacentHTML('afterend', review);
}

if (adapted) {
  // Ingredient line: the substitute takes the original's place, the original stays named.
  const warn = document.querySelector('.ingredients__item--warn .ingredients__line > span:last-child');
  // review: a written variant where the household picked oat cream as the lactose substitute
  // for cream (butter and aged Gouda stay, they are low in lactose). Oat cream really bakes
  // thinner, so the variant changes time and adds starch. Lactose-free cream behaves like
  // cream (knowledge base), so the derived view needs no change to times or amounts.
  const sub = state === 'review' ? 'Hafersahne' : 'Laktosefreie Sahne';
  if (warn) {
    warn.innerHTML = `50 ml <mark class="adapted">${sub}</mark> <span class="adapted__was">statt Sahne</span>`;
  }
  if (state === 'review') {
    document.querySelector('.ingredients').insertAdjacentHTML('beforeend',
      `<li class="ingredients__item"><label class="check"><input type="checkbox" class="check__box visually-hidden"/> <span><mark class="adapted">1 TL Maisstärke</mark> <span class="adapted__was">neu</span></span></label></li>`);
  }
  // Steps: where a step names the original, it names the substitute.
  const steps = [...document.querySelectorAll('.recipe__steps li, .recipe__steps ol > *')];
  for (const step of steps) {
    step.innerHTML = step.innerHTML
      .replace(/Sahne/g, `<mark class="adapted">${sub === 'Hafersahne' ? 'Hafersahne' : 'laktosefreie Sahne'}</mark>`);
    if (state === 'review') {
      step.innerHTML = step.innerHTML
        .replace(/45–50 Minuten/, '<mark class="adapted">50–55 Minuten</mark>')
        .replace(/in einer Schüssel mischen\./, 'in einer Schüssel mischen. <mark class="adapted">Die Stärke in wenig davon glatt rühren und dazugeben.</mark>');
    }
  }
}

const st = document.createElement('style');
st.textContent = `
.adapt{margin:var(--space-4) 0 0;display:grid;gap:var(--space-2)}
.adapt__summary{margin:0}
.adapt-review{margin-top:var(--space-4)}
.adapt-review__actions{display:flex;flex-wrap:wrap;gap:var(--space-2)}
mark.adapted{background:var(--color-accent-soft);color:inherit;border-radius:var(--radius-sm);padding:0 .15em;box-decoration-break:clone;-webkit-box-decoration-break:clone}
.adapted__was{font-size:var(--text-xs);color:var(--color-text-2);white-space:nowrap}
`;
document.head.append(st);
})();
