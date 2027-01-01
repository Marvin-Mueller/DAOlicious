// Rows that act when swiped (prototype): right ticks a shopping line or
// brings another dish into the week plan (PlanSwapRow.razor), left removes a row
// (SwipeRemove.razor, js/remove-undo.js). Each row is a small sideways scroller (CSS scroll snap)
// that rests on the row without script; when it comes to rest on its underlay, this submits the
// row's own form, exactly as a tap does, so offline taps and the live pages keep working unchanged.
// Only a deliberate sideways finger swipe counts: a trackpad, a wheel or a diagonal flick while
// scrolling the list snaps the row back instead, since an unwanted change is easy to miss.
(() => {
    const kinds = [
        {
            row: '[data-swipe-tick]', under: '.swipe-act__under', to: 1, act: row => {
                const button = row.querySelector('form[action="/shopping/tick"] button[type=submit]');
                // The tick endpoint toggles: a line already ticked (offline, or still sending) stays ticked.
                if (button?.getAttribute('aria-pressed') !== 'true') button?.form?.requestSubmit(button);
            },
        },
        {
            row: '[data-swipe-swap]', under: '.swipe-act__under', to: 1, act: (row, under) => under.form?.requestSubmit(under),
        },
        {
            row: '[data-swipe-remove]', under: '.swipe-remove__under', to: -1, act: (row, under) => under.form?.requestSubmit(under),
        },
    ];
    const settle = new WeakMap();
    const swipes = new WeakSet(); // rows the last touch swiped far enough, until they come to rest
    let touched = []; // rows under the finger: while it is down they have not come to rest
    let start = null;

    // A sheet opened from a row sits inside it, but a swipe in there does not mean the row.
    const kindsAt = target => kinds.map(kind => ({ kind, row: target.closest(kind.row) }))
        .filter(({ row }) => row && !row.contains(target.closest('[popover]')));

    const landed = (row, kind) => {
        const meant = swipes.delete(row);
        const under = row.querySelector(`:scope > ${kind.under}`);
        if (!under || Math.abs(row.scrollLeft) < under.offsetWidth - 2) return;
        row.scrollLeft = 0;
        if (meant) kind.act(row, under);
    };

    const settleSoon = (row, kind) => {
        clearTimeout(settle.get(row));
        if (touched.some(t => t.row === row)) return; // checked once the finger lifts
        settle.set(row, setTimeout(() => landed(row, kind), 140));
    };

    document.addEventListener('touchstart', e => {
        const target = e.target instanceof Element && e.touches.length === 1 ? e.target : null;
        start = target ? { x: e.touches[0].clientX, y: e.touches[0].clientY } : null;
        if (!target) return;
        touched = kindsAt(target);
        for (const { row } of touched) {
            clearTimeout(settle.get(row));
            swipes.delete(row);
        }
    }, { passive: true });

    const lifted = e => {
        if (e.touches.length > 0) return;
        const rows = touched;
        const touch = e.type === 'touchend' ? e.changedTouches[0] : null;
        if (start && touch) {
            const dx = touch.clientX - start.x;
            const dy = Math.abs(touch.clientY - start.y);
            const swiped = Math.abs(dx) > 24 && Math.abs(dx) > 2 * dy ? rows.find(({ kind }) => kind.to === Math.sign(dx)) : null;
            if (swiped) swipes.add(swiped.row);
        }
        touched = [];
        start = null;
        // The row may rest on its underlay already, with no scroll event to come.
        rows.forEach(({ row, kind }) => settleSoon(row, kind));
    };
    document.addEventListener('touchend', lifted, { passive: true });
    document.addEventListener('touchcancel', lifted, { passive: true });

    // Debounced scroll instead of scrollend: older iOS versions do not fire scrollend.
    document.addEventListener('scroll', e => {
        const row = e.target;
        const kind = row instanceof Element ? kinds.find(k => row.matches(k.row)) : null;
        if (kind) settleSoon(row, kind);
    }, { capture: true, passive: true });
})();
