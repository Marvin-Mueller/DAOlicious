// The photo viewer on the recipe page (Components/UI/RecipeGallery.razor, docs/features/own-photos.md).
// A thumbnail, the hero or a step's camera mark opens it with popovertarget; this script only
// makes it open at the tapped photo (data-viewer-index) and lets the arrow keys page through.
// Without script the viewer opens at the first photo and still swipes. Delegated, so it keeps
// working after Blazor's enhanced navigation swaps the page.
(() => {
    let wanted = 0;

    const show = (viewer, index) => {
        const track = viewer.querySelector('[data-viewer-track]');
        const slide = track?.children[index];
        if (slide) track.scrollTo({ left: slide.offsetLeft, behavior: 'instant' });
    };

    document.addEventListener('click', e => {
        const opener = e.target.closest?.('[data-viewer-index]');
        if (opener) wanted = Number(opener.dataset.viewerIndex) || 0;
    }, true);

    document.addEventListener('toggle', e => {
        if (e.target.matches?.('[data-viewer]') && e.newState === 'open') {
            show(e.target, wanted);
            e.target.querySelector('[data-viewer-track]')?.focus({ preventScroll: true });
        }
    }, true);

    document.addEventListener('keydown', e => {
        const viewer = document.querySelector('[data-viewer]:popover-open');
        if (!viewer || (e.key !== 'ArrowRight' && e.key !== 'ArrowLeft')) return;
        const track = viewer.querySelector('[data-viewer-track]');
        track.scrollBy({ left: (e.key === 'ArrowRight' ? 1 : -1) * track.clientWidth, behavior: 'smooth' });
        e.preventDefault();
    });
})();
