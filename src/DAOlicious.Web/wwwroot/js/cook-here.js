// Cooking mode: come back to the screen a form was sent from ("Was ist
// aufgebraucht?"), or open the one another device was on (CookingMode.razor). An enhanced form post follows the redirect with fetch, which drops the
// "#schritt-N" of the address, so js/cooking.js would open the first screen. The server marks
// the screen with data-cook-here; without a step in the address it becomes the address again
// and cooking.js follows it like any hash change.
(() => {
    const comeBack = () => {
        const here = document.querySelector('[data-cook] [data-cook-here]');
        if (!here || /^#schritt-\d+$/.test(location.hash)) return;
        history.replaceState(history.state, '', `${location.pathname}${location.search}#schritt-${here.dataset.cookHere}`);
        window.dispatchEvent(new HashChangeEvent('hashchange'));
    };
    window.addEventListener('pageshow', comeBack);
    window.Blazor?.addEventListener('enhancedload', comeBack);
    comeBack();
})();
