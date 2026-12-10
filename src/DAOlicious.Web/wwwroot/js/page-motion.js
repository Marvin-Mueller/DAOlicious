// Pages that move with you (wish 49d, ADR 0077, design README "Motion").
//
// A progressive layer over Blazor's enhanced navigation, not a router: on
// `enhancednavigationstart` it starts a same-document view transition whose update resolves on
// the next `enhancedload`. If the page is not there within --nav-wait, the transition is skipped
// and the page lands as it always did. Without view transitions or with reduced motion nothing
// changes. The move comes from the navigation alone (pageMove below) and travels as the view
// transition's type (forward, back, rise, sink), not as an attribute: Blazor's patch rewrites the
// attributes of <html>. css/page-motion.css draws it.
//
// Sheets and the cooking mode also close by swiping down from their top edge (touch only; the
// "Fertig" and close buttons stay the way for everyone else).
(() => {
    const reduced = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    // Transition types (Chrome 125, Safari 18.2) carry the direction; without them, no motion.
    const canMove = () => typeof document.startViewTransition === 'function'
        && 'types' in (window.ViewTransition?.prototype ?? {}) && !reduced();
    const waitMs = () => parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--nav-wait')) || 250;

    const segments = path => path.split('/').filter(Boolean).length;
    const isCooking = path => /\/kochen\/?$/.test(path);

    // The kind of move, decided from the navigation only (plan look-and-feel, "Which move").
    // from/to: paths; popped: back/forward button or swipe; inBars: the tap was in the tab bar or
    // the top bar (places, not steps). Pure, mirrored by e2e/tests/page-motion.spec.ts.
    const pageMove = (from, to, { popped = false, inBars = false } = {}) => {
        if (from === to) return 'none';
        if (isCooking(to) && !isCooking(from)) return 'rise';
        if (isCooking(from) && !isCooking(to)) return 'sink';
        if (popped) return segments(to) > segments(from) ? 'forward' : 'back';
        if (inBars) return 'none';
        return segments(to) < segments(from) ? 'back' : 'forward';
    };
    window.daoPageMove = pageMove;

    let shownPath = location.pathname;
    let popped = false;
    let tap = null; // { inBars, row, at }
    let pending = null; // resolves the running transition's update
    let running = null;

    // Captured before Blazor's own listeners, so the flags are set when its navigation starts.
    // Reset right after: a popstate Blazor ignores (a step hash in the cooking mode) must not
    // turn the next tap into a "back".
    window.addEventListener('popstate', () => { popped = true; setTimeout(() => { popped = false; }); }, true);
    document.addEventListener('click', e => {
        const link = e.target instanceof Element ? e.target.closest('a[href]') : null;
        tap = link ? { inBars: !!link.closest('.tabbar, .topbar'), row: link.closest('.row, .photo-card'), at: Date.now() } : null;
    }, true);

    const inView = el => {
        const r = el.getBoundingClientRect();
        return r.bottom > 0 && r.top < window.innerHeight && r.width > 0;
    };
    const photoName = 'recipe-photo';
    const named = () => document.querySelectorAll('[data-move-photo]');
    const name = el => { if (el) { el.style.viewTransitionName = photoName; el.dataset.movePhoto = ''; } };
    const unname = () => named().forEach(el => { el.style.viewTransitionName = ''; delete el.dataset.movePhoto; });
    const hero = () => document.querySelector('.recipe__hero');
    const thumbFor = path => [...document.querySelectorAll('.row img.row__thumb, .photo-card img.photo-card__img')]
        .find(img => img.closest('a')?.pathname === path && inView(img));

    const finish = () => {
        unname();
        running = null;
    };

    const start = () => {
        const from = shownPath;
        const to = location.pathname;
        const recentTap = tap && Date.now() - tap.at < 1000 ? tap : null;
        const move = pageMove(from, to, { popped, inBars: recentTap?.inBars ?? false });
        popped = false;
        tap = null;
        shownPath = to;
        if (move === 'none' || !canMove()) return;

        running?.skipTransition();
        // The list thumbnail (or shelf photo, 49h) grows into the recipe photo, and shrinks back into it.
        const thumb = recentTap?.row?.querySelector('img.row__thumb, img.photo-card__img');
        const growing = move === 'forward' && thumb && inView(thumb);
        if (growing) name(thumb);
        const shrinking = move === 'back' && hero() && inView(hero());
        if (shrinking) name(hero());

        let timedOut = false;
        const update = () => new Promise(resolve => {
            const timer = setTimeout(() => { timedOut = true; resolve(); }, waitMs());
            pending = () => {
                clearTimeout(timer);
                unname();
                if (growing && hero()) name(hero());
                if (shrinking) name(thumbFor(from));
                resolve();
            };
        });
        const transition = document.startViewTransition({ update, types: [move] });
        running = transition;
        transition.ready.then(() => { if (timedOut) transition.skipTransition(); }, () => { });
        transition.finished.finally(() => { if (running === transition) finish(); });
    };

    const landed = () => {
        shownPath = location.pathname;
        const done = pending;
        pending = null;
        done?.();
    };

    if (window.Blazor) {
        Blazor.addEventListener('enhancednavigationstart', start);
        Blazor.addEventListener('enhancedload', landed);
    }

    // A form inside an open sheet keeps the sheet open across the re-render (js/app.js reopens
    // it); it must not rise again then. Its motion is finished before the next frame is painted.
    let sheetStill = false;
    document.addEventListener('submit', e => {
        sheetStill = e.target instanceof Element && !!e.target.closest('[popover]');
    }, true);
    window.Blazor?.addEventListener('enhancedload', () => {
        if (!sheetStill) return;
        sheetStill = false;
        document.getAnimations()
            .filter(a => a.effect?.target instanceof Element && a.effect.target.matches('.sheet[popover]'))
            .forEach(a => a.finish());
    });

    // ---- Swipe down to close -------------------------------------------------------------
    const grip = 56; // px from the top edge that start a swipe (grabber and title row)
    const targets = [
        {
            find: t => t.closest('.sheet[popover]'),
            atTop: panel => panel.scrollTop <= 0,
            fromTop: (panel, y) => y - panel.getBoundingClientRect().top <= grip,
            close: panel => panel.hidePopover(),
        },
        {
            find: t => t.closest('.cook__top') ? t.closest('.cook') : null,
            atTop: () => window.scrollY <= 0,
            fromTop: () => true,
            close: panel => panel.querySelector('[data-swipe-close]')?.click(),
        },
    ];

    let drag = null;
    document.addEventListener('touchstart', e => {
        drag = null;
        if (e.touches.length !== 1 || reduced() || !(e.target instanceof Element)) return;
        const y = e.touches[0].clientY;
        for (const target of targets) {
            const panel = target.find(e.target);
            if (panel && target.atTop(panel) && target.fromTop(panel, y)) {
                drag = { target, panel, y0: y, x0: e.touches[0].clientX, t0: e.timeStamp, dy: 0, on: false };
                return;
            }
        }
    }, { passive: true });

    document.addEventListener('touchmove', e => {
        if (!drag) return;
        const t = e.touches[0];
        const dy = t.clientY - drag.y0;
        if (!drag.on) {
            // Decide once the finger clearly moves: down and more down than sideways.
            if (Math.abs(dy) < 8 && Math.abs(t.clientX - drag.x0) < 8) return;
            if (dy <= 0 || Math.abs(t.clientX - drag.x0) > dy) { drag = null; return; }
            drag.on = true;
            drag.panel.dataset.dragging = '';
        }
        e.preventDefault();
        drag.dy = Math.max(0, dy);
        drag.panel.style.transform = `translateY(${drag.dy}px)`;
    }, { passive: false });

    const release = e => {
        const d = drag;
        drag = null;
        if (!d?.on) return;
        delete d.panel.dataset.dragging;
        const speed = d.dy / Math.max(1, e.timeStamp - d.t0);
        const shut = d.dy > d.panel.getBoundingClientRect().height * 0.3 || (d.dy > 40 && speed > 0.5);
        if (!shut) { d.panel.style.transform = ''; return; }
        if (d.panel.matches('[popover]')) {
            // The sheet's own closing transition takes it the rest of the way down.
            d.panel.style.transform = '';
            d.target.close(d.panel);
        } else {
            d.target.close(d.panel);
            // Offline or nothing to go to: never leave the page half pulled down.
            setTimeout(() => { if (d.panel.isConnected) d.panel.style.transform = ''; }, 1500);
        }
    };
    document.addEventListener('touchend', release);
    document.addEventListener('touchcancel', e => { if (drag?.on) { drag.dy = 0; release(e); } else drag = null; });
})();
