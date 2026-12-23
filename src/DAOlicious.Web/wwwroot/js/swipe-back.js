// Swipe back from the left edge (prototype, docs/features/redesign.md). The installed app runs without the
// browser's own back gesture, so on a sub-page (one with a back link) a finger that starts at the
// left edge pulls the page to the right; let go past 35 % of the width or with a quick flick and
// the page leaves and the one before shows, else it springs back. Only in the app installed on an
// iPhone or iPad (navigator.standalone, Apple only): Safari and Android have a back gesture of
// their own and the two would fight. Reduced motion: the page does not follow the finger, a
// finished swipe still goes back.
//
// The page moves by `left` (position: relative), not by a transform: a transform would become the
// containing block of the page's fixed bars (back button, dock) and throw them off screen. While
// it is pulled, html and body clip sideways: else the pulled page widens the document, the layout
// viewport grows with it and bars fixed to its bottom (the dock) leave the screen.
(() => {
    const edge = 24; // px from the left edge that start a swipe
    const standalone = () => navigator.standalone === true;
    const reduced = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
    let drag = null;

    const backLink = () => document.querySelector('.main .back-link');
    const page = () => document.querySelector('.main');

    const place = (el, dx) => {
        for (const box of [document.documentElement, document.body]) box.style.overflowX = dx > 0 ? 'clip' : '';
        el.style.position = dx > 0 ? 'relative' : '';
        el.style.left = dx > 0 ? `${dx}px` : '';
        el.style.boxShadow = dx > 0 ? 'var(--shadow-float)' : '';
        el.style.background = dx > 0 ? 'var(--color-bg)' : '';
    };
    let springing = null; // the transitionend listener of a spring back still running
    let fallback = 0; // the timer that brings the page back when going back landed nowhere
    const settle = el => {
        if (springing) el.removeEventListener('transitionend', springing);
        springing = null;
        place(el, 0);
        el.style.transition = '';
    };

    document.addEventListener('touchstart', e => {
        if (!standalone() || e.touches.length !== 1 || e.touches[0].clientX > edge) return;
        if (window.dao?.swipedBack || !backLink() || document.querySelector(':popover-open')) return;
        clearTimeout(fallback);
        const t = e.touches[0];
        settle(page());
        drag = { x: t.clientX, y: t.clientY, at: e.timeStamp, dx: 0, v: 0, sideways: null, el: page(), width: window.innerWidth };
    }, { passive: true });

    document.addEventListener('touchmove', e => {
        if (!drag) return;
        const t = e.touches[0];
        const dx = t.clientX - drag.x;
        if (drag.sideways === null) {
            if (Math.abs(dx) < 6 && Math.abs(t.clientY - drag.y) < 6) return;
            drag.sideways = Math.abs(dx) > Math.abs(t.clientY - drag.y);
            if (!drag.sideways) { drag = null; return; }
        }
        e.preventDefault();
        drag.v = (dx - drag.dx) / Math.max(1, e.timeStamp - drag.at);
        drag.at = e.timeStamp;
        drag.dx = Math.max(0, dx);
        if (!reduced()) place(drag.el, drag.dx);
    }, { passive: false });

    const end = () => {
        if (!drag) return;
        const { el, dx, v, sideways, width } = drag;
        drag = null;
        if (!sideways) return; // a tap near the edge
        const going = dx > width * 0.35 || (dx > 30 && v > 0.5);
        if (!going) {
            el.style.transition = 'left var(--dur-liquid) var(--ease-liquid), box-shadow var(--dur-liquid) var(--ease)';
            el.style.left = '0px';
            el.style.boxShadow = '';
            springing = () => settle(el);
            el.addEventListener('transitionend', springing, { once: true });
            return;
        }
        // The page leaves the screen; the next one comes without another move on top.
        window.dao = window.dao ?? {};
        window.dao.swipedBack = true;
        const link = backLink();
        const leave = reduced() ? Promise.resolve() : new Promise(done => {
            el.style.transition = 'left var(--dur-page) var(--ease-out)';
            requestAnimationFrame(() => { place(el, width); });
            el.addEventListener('transitionend', done, { once: true });
            setTimeout(done, 400);
        });
        leave.then(() => {
            if (history.length > 1) history.back(); else link?.click();
            // Nothing landed yet (slow, or offline without a stored copy): the page comes back
            // into view, but no new swipe is taken while going back may still land; it counts
            // as failed only after the app's own time limit for a page.
            clearTimeout(fallback);
            fallback = setTimeout(() => {
                if (!window.dao?.swipedBack) return;
                settle(page());
                fallback = setTimeout(reset, 10000);
            }, 1500);
        });
    };
    document.addEventListener('touchend', end);
    document.addEventListener('touchcancel', () => {
        if (!drag) return;
        settle(drag.el);
        drag = null;
    });

    // Blazor patches the page into the same element: the new page must not inherit the push.
    function reset() {
        clearTimeout(fallback);
        const el = page();
        if (el) settle(el);
        if (window.dao) window.dao.swipedBack = false;
    }
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', reset));
    window.addEventListener('pageshow', reset);
})();
