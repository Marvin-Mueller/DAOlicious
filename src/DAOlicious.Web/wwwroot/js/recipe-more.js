// The "⋯" sheet on the recipe page (wish 49i). A row that opens another sheet (share, note)
// hands over: this sheet closes and the other one rises alone, instead of stacking on top.
// Rows that leave for a place on the page or a new tab close the sheet too. Without script
// the popover attributes still open the second sheet (on top) and the links still work.
// Delegated, so it also works after Blazor's enhanced navigation swaps the page.
(() => {
    document.addEventListener('click', e => {
        const row = e.target.closest?.('[data-more-sheet] [data-more-then], [data-more-sheet] [data-more-close]');
        if (!row) return;
        const sheet = row.closest('[data-more-sheet]');
        const next = row.matches('[data-more-then]') ? document.getElementById(row.getAttribute('popovertarget')) : null;
        try {
            if (next) e.preventDefault(); // skip the built-in toggle, which would stack the sheets
            if (sheet.matches(':popover-open')) sheet.hidePopover();
            if (next && !next.matches(':popover-open')) next.showPopover();
        } catch { /* no popover support: the attributes alone do the work */ }
    });
})();
