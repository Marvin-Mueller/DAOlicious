// The market in the top line of the shopping list was chosen, changed or ended: the new one glides
// in (css/market-line.css). Only on a change while the page is open, never when it is opened, and
// only its name: that it is shut stands there at once.
(() => {
    if (!window.Blazor) return;
    const line = () => document.querySelector('[data-trip-line]');
    let before = line()?.dataset.tripLine;

    Blazor.addEventListener('enhancedload', () => {
        const el = line();
        const now = el?.dataset.tripLine;
        const changed = before !== undefined && now !== undefined && now !== before;
        before = now;
        if (!changed) return;
        delete el.dataset.tripSwapped;
        void el.offsetWidth; // a second change while the first still runs starts anew
        el.dataset.tripSwapped = '';
        el.addEventListener('animationend', () => { delete el.dataset.tripSwapped; }, { once: true });
    });
})();
