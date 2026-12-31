// Photo shelves on the recipe list (css/photo-shelves.css): a card shimmers in its
// photo's colour while the photo loads; once the photo is painted the shimmer stops, so no
// animation keeps running behind finished photos. A photo that cannot be loaded is hidden
// (data-missing), what lies under it stays. Without this script the shimmer simply
// stays hidden under the photo. Delegated, so it survives Blazor's enhanced navigation.
(() => {
    const host = img => img.closest('.photo-card__photo, .photo-tile');
    const done = img => {
        host(img)?.setAttribute('data-loaded', '');
        host(img)?.toggleAttribute('data-missing', img.naturalWidth === 0);
    };
    const scan = () => document.querySelectorAll('img.photo-card__img').forEach(img => {
        if (img.complete) done(img);
    });

    const settle = e => {
        if (e.target instanceof HTMLImageElement && e.target.matches('.photo-card__img')) done(e.target);
    };
    document.addEventListener('load', settle, true);
    document.addEventListener('error', settle, true);

    if (window.Blazor) Blazor.addEventListener('enhancedload', scan);
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', scan);
    else scan();
})();
