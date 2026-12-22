// Swipe right to tick a shopping line (prototype). Each open line is a small sideways scroller
// (.shop-swipe, CSS scroll snap, row-reverse so it rests on the row without script); when it
// comes to rest on the "done" underlay, this submits the line's own tick form, exactly as a tap
// does, so offline ticking (js/offline.js) and the live list keep working unchanged.
// Only a deliberate sideways finger swipe ticks: a trackpad, a wheel or a diagonal flick while
// scrolling the list snaps the line back instead, since an unwanted tick is easy to miss.
(() => {
    const settle = new WeakMap();
    const swipes = new WeakMap();
    let start = null;

    const landed = row => {
        const under = row.querySelector('.shop-swipe__under');
        if (!under || Math.abs(row.scrollLeft) < under.offsetWidth - 2) return;
        const meant = swipes.get(row);
        swipes.delete(row);
        row.scrollLeft = 0;
        if (!meant) return;
        const button = row.querySelector('form[action="/shopping/tick"] button[type=submit]');
        // The tick endpoint toggles: a line already ticked (offline, or still sending) stays ticked.
        if (button?.getAttribute('aria-pressed') !== 'true') button?.form?.requestSubmit(button);
    };

    document.addEventListener('touchstart', e => {
        const row = e.target instanceof Element ? e.target.closest('[data-swipe-tick]') : null;
        start = row && e.touches.length === 1 ? { row, x: e.touches[0].clientX, y: e.touches[0].clientY } : null;
    }, { passive: true });

    document.addEventListener('touchend', e => {
        const touch = e.changedTouches[0];
        if (!start || !touch) return;
        const dx = Math.abs(touch.clientX - start.x);
        const dy = Math.abs(touch.clientY - start.y);
        if (dx > 24 && dx > 2 * dy) swipes.set(start.row, true);
        start = null;
    }, { passive: true });

    // Debounced scroll instead of scrollend: older iOS versions do not fire scrollend.
    document.addEventListener('scroll', e => {
        const row = e.target;
        if (!(row instanceof Element) || !row.matches('[data-swipe-tick]')) return;
        clearTimeout(settle.get(row));
        settle.set(row, setTimeout(() => landed(row), 140));
    }, { capture: true, passive: true });
})();
