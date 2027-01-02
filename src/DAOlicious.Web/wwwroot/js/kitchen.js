// The household's kitchen (docs/plans/kitchen-fit.md): a form with data-return-here comes back to the
// address as it is now, the open cooking step included, and what it changed shows itself once.
(() => {
    const KEY = 'dao-kitchen-changed';
    document.addEventListener('submit', event => {
        const back = event.target.closest?.('form[data-return-here]')?.elements.returnUrl;
        if (!back) return;
        back.value = `${location.pathname}${location.search}${location.hash}`;
        sessionStorage.setItem(KEY, '1');
    });
    const show = () => {
        if (!sessionStorage.getItem(KEY)) return;
        sessionStorage.removeItem(KEY);
        for (const chip of document.querySelectorAll('.oven-chip')) chip.classList.add('timer-chip--started');
    };
    window.addEventListener('pageshow', show);
    window.Blazor?.addEventListener('enhancedload', show);
})();
