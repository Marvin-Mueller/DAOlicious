// Photo shelves on the recipe list (wish 49h, css/photo-shelves.css): a card shimmers in its
// photo's colour while the photo loads; once the photo is painted the shimmer stops, so no
// animation keeps running behind finished photos. Without this script the shimmer simply
// stays hidden under the photo. Delegated, so it survives Blazor's enhanced navigation.
(() => {
    const host = img => img.closest('.photo-card__photo, .photo-tile');
    const done = img => host(img)?.setAttribute('data-loaded', '');
    const scan = () => document.querySelectorAll('img.photo-card__img').forEach(img => {
        if (img.complete && img.naturalWidth > 0) done(img);
    });

    document.addEventListener('load', e => {
        if (e.target instanceof HTMLImageElement && e.target.matches('.photo-card__img')) done(e.target);
    }, true);

    if (window.Blazor) Blazor.addEventListener('enhancedload', scan);
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', scan);
    else scan();
})();
