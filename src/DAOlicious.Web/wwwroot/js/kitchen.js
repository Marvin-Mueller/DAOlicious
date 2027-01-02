// The household's kitchen (docs/plans/kitchen-fit.md): after the answer on the sheet of an oven temperature the page
// comes back to the cooking step it was on (an enhanced form post follows the redirect with fetch, which drops the
// "#schritt-N" of the address, as in js/cook-here.js), and the changed temperatures show themselves once. The sheet
// closes by data-close-sheet (js/app.js).
(() => {
    const KEY = 'dao-kitchen-changed';
    // Blazor cancels the native submit of every enhanced form, so "cancelled" says nothing; offline is asked directly.
    document.addEventListener('submit', event => {
        const form = event.target.closest?.('form[data-return-here]');
        if (!form || !navigator.onLine) return;
        form.elements.returnUrl.value = `${location.pathname}${location.search}${location.hash}`;
        sessionStorage.setItem(KEY, JSON.stringify({ page: location.pathname, step: location.hash }));
    });
    const show = () => {
        const kept = sessionStorage.getItem(KEY);
        if (!kept) return;
        sessionStorage.removeItem(KEY);
        const { page, step } = JSON.parse(kept);
        if (page !== location.pathname) return;
        if (/^#schritt-\d+$/.test(step) && !location.hash && document.querySelector('[data-cook]')) {
            history.replaceState(history.state, '', `${location.pathname}${location.search}${step}`);
            window.dispatchEvent(new HashChangeEvent('hashchange'));
        }
        for (const chip of document.querySelectorAll('.oven-chip')) chip.classList.add('step-chip--changed');
    };
    window.addEventListener('pageshow', show);
    window.Blazor?.addEventListener('enhancedload', show);
})();
