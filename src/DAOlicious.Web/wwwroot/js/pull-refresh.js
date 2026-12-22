// Pull to refresh on the five places (prototype): the logo grows with the pull and blooms when
// the finger lets go. Only in the app installed on an iPhone or iPad (navigator.standalone,
// Apple only): browsers and Android bring their own pull to refresh and the two would fight.
//
// The page moves by `top` (position: relative), not by a transform: a transform makes the page
// the containing block of its fixed bars, and they would leave their place with it.
(() => {
    const full = 110; // px of pull that count
    const rest = 64; // px the page stays down while it refreshes
    const reduced = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
    const onPlace = () => document.querySelector('.tabbar .nav-item[aria-current="page"]') !== null;
    const logo = () => document.querySelector('.pull-logo');
    const main = () => document.querySelector('.main');
    let drag = null;
    let busy = false;
    let landed = null; // called once the refreshed page is there
    window.Blazor?.addEventListener('enhancedload', () => landed?.());

    const shift = y => {
        const el = main();
        if (!el) return;
        el.style.position = y ? 'relative' : '';
        el.style.top = y ? `${y}px` : '';
    };
    // Lets the page glide to y; Web Animations, because the style itself must already be final.
    const glide = (from, to) => {
        shift(to);
        if (!reduced()) main()?.animate([{ position: 'relative', top: `${from}px` }, { position: 'relative', top: `${to}px` }], { duration: 320, easing: 'cubic-bezier(0.2, 0, 0, 1)' });
    };
    const show = pull => logo()?.style.setProperty('--pull', pull);
    const hide = () => {
        const el = logo();
        if (!el) return;
        el.classList.add('is-leaving');
        setTimeout(() => {
            el.classList.remove('is-leaving', 'is-held');
            el.style.removeProperty('--pull');
        }, 200);
    };

    const refresh = async from => {
        busy = true;
        glide(from, rest);
        logo()?.classList.add('is-held');
        const mark = logo()?.querySelector('.logo-bloom');
        if (mark) window.dao.bloom(mark);
        // The bloom is seen in full; a slow answer keeps the logo a little longer, a lost one not for ever.
        const path = location.pathname;
        const fresh = new Promise(resolve => {
            landed = () => {
                landed = null;
                // The patch took the shift away; the logo still needs its room until the page glides up.
                if (location.pathname === path) shift(rest);
                resolve();
            };
            setTimeout(resolve, 4000);
        });
        window.dao.refresh();
        await Promise.all([fresh, new Promise(resolve => { setTimeout(resolve, 900); })]);
        landed = null;
        // On another page meanwhile, the patch has dropped the shift already.
        if (main()?.style.top) glide(rest, 0);
        hide();
        busy = false;
    };

    const move = e => {
        const touch = e.touches[0];
        const dx = touch.clientX - drag.x;
        const dy = touch.clientY - drag.y;
        if (!drag.on) {
            if (dx === 0 && dy === 0) return;
            // The first move decides: only straight down is a pull, all else stays the browser's.
            if (e.touches.length > 1 || !e.cancelable || dy <= Math.abs(dx) || window.scrollY > 0) { stop(); return; }
            drag.on = true;
        }
        e.preventDefault(); // else iOS stretches the page on top of the pull
        drag.pull = Math.max(0, Math.min(1.25, dy / full));
        drag.shift = Math.max(0, Math.min(90, dy * 0.45));
        shift(drag.shift);
        show(drag.pull);
    };
    const stop = () => {
        document.removeEventListener('touchmove', move);
        const last = drag;
        drag = null;
        return last;
    };

    // The blocking listener exists only while a finger that started at the very top is down, so
    // ordinary scrolling never waits for script.
    document.addEventListener('touchstart', e => {
        if (drag) { const last = stop(); if (last.on) { glide(last.shift, 0); hide(); } return; }
        if (busy || navigator.standalone !== true || e.touches.length !== 1 || window.scrollY > 0 || !onPlace()) return;
        if (!(e.target instanceof Element) || !e.target.closest('.main, .topbar')) return;
        if (e.target.closest('[popover], dialog, input, textarea, select, .leaflet-container') || document.querySelector(':popover-open')) return;
        drag = { x: e.touches[0].clientX, y: e.touches[0].clientY, on: false, pull: 0, shift: 0 };
        document.addEventListener('touchmove', move, { passive: false });
    }, { passive: true });
    for (const type of ['touchend', 'touchcancel']) {
        document.addEventListener(type, () => {
            const last = drag && stop();
            if (!last?.on) return;
            if (type === 'touchend' && last.pull >= 1) { void refresh(last.shift); return; }
            glide(last.shift, 0);
            hide();
        }, { passive: true });
    }
})();
