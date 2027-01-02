// The household's kitchen (docs/plans/kitchen-fit.md): the sheet of an oven temperature closes on its answer, the
// page comes back to the cooking step it was on (an enhanced form post follows the redirect with fetch, which drops
// the "#schritt-N" of the address, as in js/cook-here.js), and the changed temperatures show themselves once.
(() => {
    const KEY = 'dao-kitchen-changed';
    document.addEventListener('submit', event => {
        const form = event.target.closest?.('form[data-return-here]');
        if (!form) return;
        form.elements.returnUrl.value = `${location.pathname}${location.search}${location.hash}`;
        sessionStorage.setItem(KEY, location.hash || '#');
        // After the form's data was read.
        setTimeout(() => form.closest('[popover]')?.hidePopover(), 0);
    });
    const show = () => {
        const step = sessionStorage.getItem(KEY);
        if (!step) return;
        sessionStorage.removeItem(KEY);
        if (/^#schritt-\d+$/.test(step) && !location.hash && document.querySelector('[data-cook]')) {
            history.replaceState(history.state, '', `${location.pathname}${location.search}${step}`);
            window.dispatchEvent(new HashChangeEvent('hashchange'));
        }
        for (const chip of document.querySelectorAll('.oven-chip')) chip.classList.add('timer-chip--started');
    };
    window.addEventListener('pageshow', show);
    window.Blazor?.addEventListener('enhancedload', show);
})();
