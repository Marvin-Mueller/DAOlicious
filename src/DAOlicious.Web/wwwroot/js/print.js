// Print buttons ([data-print]: recipe, shopping list, week plan): hidden without script, because only a
// script can open the print dialog. The browser menu prints the same view (css/print.css).
// Delegated, so it also works after Blazor's enhanced navigation swaps the page.
(() => {
    if (typeof window.print !== 'function') return;

    const reveal = () => document.querySelectorAll('[data-print][hidden]').forEach(el => el.hidden = false);

    // A print button inside a sheet (the kitchen card's share sheet) closes the sheet first,
    // so the paper shows the page and not the sheet on top of it.
    // An option changed right before the tap (a typed title is sent when its field is left) is
    // still on its way: print the page that arrives, not the one it replaces. Leaving for
    // another page meanwhile drops the print.
    const waitMs = 10000;
    const photoMs = 4000;
    let printBy = 0;
    let printPath = '';
    const print = () => {
        printBy = 0;
        // Safari only prints once no request is open: let go of the live stream first (js/app.js).
        window.dao?.pauseLive?.();
        window.print();
    };
    // Photos that are still loading would leave holes on the paper; a dead one must not stop it.
    const printWithPhotos = () => {
        const missing = [...document.querySelectorAll('.menu-sheets img')].filter(img => !img.complete);
        if (missing.length === 0) { print(); return; }
        const path = location.pathname;
        Promise.race([
            Promise.allSettled(missing.map(img => img.decode())),
            new Promise(done => setTimeout(done, photoMs)),
        ]).then(() => { if (location.pathname === path) print(); });
    };

    // A small photo stretched across the sheet prints as mush: it stands on the page as a picture instead.
    const sharpFrom = 640;
    const sizeUp = img => {
        if (img.matches?.('.menu-recipe__photo img') && img.naturalWidth > 0)
            img.parentElement.classList.toggle('menu-recipe__photo--small', img.naturalWidth < sharpFrom);
    };
    document.addEventListener('load', e => sizeUp(e.target), true);

    document.addEventListener('click', e => {
        const button = e.target.closest?.('[data-print]');
        if (!button) return;
        const sheet = button.closest('[popover]');
        if (sheet?.matches(':popover-open')) sheet.hidePopover();
        if (document.querySelector('form[data-autosubmit][aria-busy="true"]')) {
            printBy = Date.now() + waitMs;
            printPath = location.pathname;
        } else printWithPhotos();
    });
    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', () => {
        reveal();
        document.querySelectorAll('.menu-recipe__photo img').forEach(sizeUp);
        if (Date.now() < printBy && location.pathname === printPath) printWithPhotos();
        printBy = 0;
    });
    reveal();
    document.querySelectorAll('.menu-recipe__photo img').forEach(sizeUp);
})();
