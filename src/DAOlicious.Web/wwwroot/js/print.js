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
    let printBy = 0;
    let printPath = '';
    const print = () => {
        printBy = 0;
        // Safari only prints once no request is open: let go of the live stream first (js/app.js).
        window.dao?.pauseLive?.();
        window.print();
    };

    document.addEventListener('click', e => {
        const button = e.target.closest?.('[data-print]');
        if (!button) return;
        const sheet = button.closest('[popover]');
        if (sheet?.matches(':popover-open')) sheet.hidePopover();
        if (document.querySelector('form[data-autosubmit][aria-busy="true"]')) {
            printBy = Date.now() + waitMs;
            printPath = location.pathname;
        } else print();
    });
    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', () => {
        reveal();
        if (Date.now() < printBy && location.pathname === printPath) print();
        printBy = 0;
    });
    reveal();
})();
