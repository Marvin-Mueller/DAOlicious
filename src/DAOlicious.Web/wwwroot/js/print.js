// Print button on the recipe page ([data-print]): hidden without script, because only a
// script can open the print dialog. The browser menu prints the same view (css/print.css).
// Delegated, so it also works after Blazor's enhanced navigation swaps the page.
(() => {
    if (typeof window.print !== 'function') return;

    const reveal = () => document.querySelectorAll('[data-print][hidden]').forEach(el => el.hidden = false);

    document.addEventListener('click', e => {
        if (e.target.closest?.('[data-print]')) window.print();
    });
    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', reveal);
    reveal();
})();
