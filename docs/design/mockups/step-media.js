// Mock-up of step photos and videos (ADR 0060, plan docs/plans/auto-2026-12-08-step-media-design.md).
// Not shipped code: it rewrites the live cooking mode in the browser so the mock-up uses the
// real tokens and components. Render: start the app with demo data (skill check-ui), open
// `/recipe/<id>/kochen` at 390 px, go to step 1, set `window.MOCK_STATE` and evaluate this
// file, e.g. with Playwright `page.evaluate(...)`, in light and dark. The UI texts are
// German on purpose: draft wording for the locale files. The picture is a neutral tile.
//   source   a step with the source's picture, caption and "Video zum Schritt"
//   own      the household's own picture with "Euer Foto" and the remove button
//   none     a step without a picture: only the quiet "Foto zu diesem Schritt" button
(() => {
const state = window.MOCK_STATE ?? 'source';
const svg = paths => `<svg class="icon" viewBox="0 0 24 24" width="24" height="24" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="1.75" stroke-linecap="round" stroke-linejoin="round">${paths}</svg>`;
const camera = svg('<path d="M4 8h3l2-3h6l2 3h3v11H4z" /><circle cx="12" cy="13" r="3.5" />');
const external = svg('<path d="M14 4h6v6" /><path d="M20 4 11 13" /><path d="M18 14v5H5V6h5" />');
const x = svg('<path d="M6 6l12 12" /><path d="M18 6 6 18" />');

document.head.insertAdjacentHTML('beforeend', `
<style id="mock-step-media">
  .cook-step__media { position: relative; display: grid; gap: var(--space-1); margin: var(--space-3) 0 0; }
  .cook-step__pic { display: grid; place-items: center; width: 100%; aspect-ratio: 4 / 3; max-height: 40vh; border-radius: var(--radius-lg);
    background: linear-gradient(135deg, var(--color-accent-soft), var(--color-surface-2, var(--color-line))); color: var(--color-text-2); }
  .cook-step__media figcaption { display: flex; justify-content: space-between; gap: var(--space-2); font-size: var(--text-sm); color: var(--color-text-2); }
  .cook-step__media figcaption a { display: inline-flex; gap: var(--space-1); align-items: center; color: var(--color-text); text-underline-offset: 0.2em; }
  .cook-step__media .icon-btn { position: absolute; top: var(--space-2); right: var(--space-2); background: var(--color-surface); }
  .cook-step__add { margin-top: var(--space-3); }
</style>`);

const step = document.querySelector('.cook-step.is-current') ?? document.querySelectorAll('.cook-step')[1];
const text = step?.querySelector('.cook-step__text');
let html;
if (state === 'source') {
  html = `<figure class="cook-step__media"><span class="cook-step__pic" role="img" aria-label="Bild zum Schritt">${camera}</span>
    <figcaption><span>Bild: rezepte.example</span><a href="#">${external}Video zum Schritt</a></figcaption></figure>
    <button type="button" class="btn btn--quiet cook-step__add">${camera}Foto zu diesem Schritt</button>`;
} else if (state === 'own') {
  html = `<figure class="cook-step__media"><span class="cook-step__pic" role="img" aria-label="Euer Foto">${camera}</span>
    <button type="button" class="icon-btn" aria-label="Foto entfernen">${x}</button>
    <figcaption><span>Euer Foto</span></figcaption></figure>`;
} else {
  html = `<button type="button" class="btn btn--quiet cook-step__add">${camera}Foto zu diesem Schritt</button>`;
}
text?.insertAdjacentHTML('afterend', html);
})();
