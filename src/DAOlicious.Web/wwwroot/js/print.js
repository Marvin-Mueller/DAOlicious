// Print buttons ([data-print]: recipe, shopping list, week plan): hidden without script, because only a
// script can open the print dialog. The browser menu prints the same view (css/print.css).
// Delegated, so it also works after Blazor's enhanced navigation swaps the page.
(() => {
    if (typeof window.print !== 'function') return;

    const reveal = () => document.querySelectorAll('[data-print][hidden]').forEach(el => el.hidden = false);

    // A print button inside a sheet (the kitchen card's share sheet) closes the sheet first,
    // so the paper shows the page and not the sheet on top of it.
    document.addEventListener('click', e => {
        const button = e.target.closest?.('[data-print]');
        if (!button) return;
        const sheet = button.closest('[popover]');
        if (sheet?.matches(':popover-open')) sheet.hidePopover();
        // Safari only prints once no request is open: let go of the live stream first (js/app.js).
        window.dao?.pauseLive?.();
        window.print();
    });
    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', reveal);
    reveal();
})();
