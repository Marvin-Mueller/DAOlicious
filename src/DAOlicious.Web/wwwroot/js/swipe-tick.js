// Swipe right to tick a shopping line (prototype). Each open line is a small sideways scroller
// (.shop-swipe, CSS scroll snap, row-reverse so it rests on the row without script); when it
// comes to rest on the "done" underlay, this submits the line's own tick form, exactly as a tap
// does, so offline ticking (js/offline.js) and the live list keep working unchanged.
(() => {
    const settle = new WeakMap();

    const landed = row => {
        const under = row.querySelector('.shop-swipe__under');
        if (!under || Math.abs(row.scrollLeft) < under.offsetWidth - 2) return;
        const button = row.querySelector('form[action="/shopping/tick"] button[type=submit]');
        row.scrollLeft = 0;
        // The tick endpoint toggles: a line already ticked (offline, or still sending) stays ticked.
        if (button?.getAttribute('aria-pressed') !== 'true') button?.form?.requestSubmit(button);
    };

    // Debounced scroll instead of scrollend: older iOS versions do not fire scrollend.
    document.addEventListener('scroll', e => {
        const row = e.target;
        if (!(row instanceof Element) || !row.matches('[data-swipe-tick]')) return;
        clearTimeout(settle.get(row));
        settle.set(row, setTimeout(() => landed(row), 140));
    }, { capture: true, passive: true });
})();
