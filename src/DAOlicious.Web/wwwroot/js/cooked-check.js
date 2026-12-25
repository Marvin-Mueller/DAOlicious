// "Gekocht" on the start page became "Im Tagebuch": its check mark draws itself (css/motion.css).
// Only with the page that answers the tap, never when a page opens with the dish already logged.
// The dish may stand in another place then, so its plan entry finds it again.
(() => {
    let meal = null;

    document.addEventListener('submit', e => {
        const id = e.target instanceof HTMLFormElement && e.target.matches('.today-card__cooked') ? e.target.elements.mealId : null;
        meal = id?.value ?? null;
    }, true);

    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', () => {
        const done = meal && document.querySelector(`[data-logged-meal="${CSS.escape(meal)}"]`);
        if (!done) return; // the page's first part, or a dish that could not be logged
        meal = null;
        done.setAttribute('data-just-logged', '');
        // Off again once drawn, so a mark that is hidden and shown again stays still.
        Promise.allSettled(done.getAnimations({ subtree: true }).map(a => a.finished)).then(() => done.removeAttribute('data-just-logged'));
    }));
})();
