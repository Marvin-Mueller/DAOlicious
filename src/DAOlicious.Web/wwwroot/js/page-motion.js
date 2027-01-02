// Pages that move with you (ADR 0077, design README "Motion").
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
    // With reduced motion every move becomes a short cross-fade (type "fade"), as Apple advises:
    // nothing slides, but the change of page is still seen.
    const canMove = () => typeof document.startViewTransition === 'function'
        && 'types' in (window.ViewTransition?.prototype ?? {});
    const waitMs = () => parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--nav-wait')) || 250;

    const segments = path => path.split('/').filter(Boolean).length;
    const isCooking = path => /\/cook\/?$/.test(path);

    // The kind of move, decided from the navigation only (plan look-and-feel, "Which move").
    // from/to: paths; popped: back/forward button or swipe; inBars: the tap was in the tab bar or
    // the top bar (places, not steps); inTabs: the tap was a tab (a cross-fade while the tab
    // pill slides over, prototype); inSeg: the tap was a segment of a segmented control on the
    // page (a cross-fade while its knob glides, also between two views of one page) or a choice on it
    // that leads back to this page; inSheet: the
    // tap was a choice in an open sheet that leads back to this page; inTheme: the tap chose light
    // or dark (the new look spreads from the finger); inFilter: the tap changed what the recipe list
    // shows (its cards glide to their new places); inBack: the tap was a page's back button;
    // inSub: it was the round button, whose pages are steps to come back from. Pure, mirrored by e2e/tests/page-motion.spec.ts.
    const pageMove = (from, to, { popped = false, inBars = false, inTabs = false, inSeg = false, inSheet = false, inTheme = false, inFilter = false, inBack = false, inSub = false } = {}) => {
        if (inTheme && !popped) return 'theme';
        if (inFilter && !popped && from === to) return 'filter';
        if (inSheet && !popped) return 'none';
        if (inSeg && !popped) return 'seg';
        if (from === to) return 'none';
        if (inTabs && !popped) return 'tab';
        if (isCooking(to) && !isCooking(from)) return 'rise';
        if (isCooking(from) && !isCooking(to)) return 'sink';
        if (popped) return segments(to) > segments(from) ? 'forward' : 'back';
        if (inBack) return 'back';
        if (inSub) return 'forward';
        if (inBars) return 'none';
        return segments(to) < segments(from) ? 'back' : 'forward';
    };
    window.daoPageMove = pageMove;

    let shownPath = location.pathname;
    let shownSearch = location.search; // a filtered list keeps its spot apart from the plain one
    let popped = false;
    let tap = null; // { inBars, row, at }
    let pending = null; // resolves the running transition's update
    let running = null;

    // A filter taken away, a category or an order: a link back to the recipe list with another query.
    const changesList = link => link.pathname === location.pathname && link.search !== location.search
        && document.querySelector('form[data-filter-form]') !== null;

    // Captured before Blazor's own listeners, so the flags are set when its navigation starts.
    // Reset right after: a popstate Blazor ignores (a step hash in the cooking mode) must not
    // turn the next tap into a "back".
    window.addEventListener('popstate', () => { popped = true; setTimeout(() => { popped = false; }); }, true);
    document.addEventListener('click', e => {
        const link = e.target instanceof Element ? e.target.closest('a[href]') : null;
        // A choice in an open sheet comes back to this page, straight or by way of an address that
        // stores it (returnUrl): the sheet stays, nothing moves.
        const back = link?.closest('[popover]') ? new URL(link.href).searchParams.get('returnUrl') : null;
        const inSheet = back !== null && new URL(back, location.href).pathname === location.pathname;
        const inSeg = !!link?.closest('.segmented') && !link.closest('[popover]');
        const inTheme = !!link?.closest('[data-theme-switch]') && link.getAttribute('aria-current') !== 'page';
        tap = link ? { inBars: !!link.closest('.tabbar, .topbar'), inTabs: !!link.closest('.tabbar'), inSeg, inSheet, inTheme, inFilter: changesList(link), inBack: link.matches('.back-link'), inSub: link.matches('.topbar__me'), fromSheet: !!link.closest('[popover]'), x: e.clientX, y: e.clientY, row: link.closest('.row, .photo-card'), link, at: Date.now() } : null;
    }, true);

    // "Anzeigen" in the open filter sheet. The live search sends the same form while typing, and
    // Enter in its field names the same button: neither moves the list.
    document.addEventListener('submit', e => {
        const shows = e.submitter?.matches('[data-filter-apply]') && e.submitter.closest(':popover-open');
        // A choice stored by an address of its own (returnUrl) comes back to this page: in a sheet
        // nothing moves, on the page what it changed fades over.
        const back = e.target.method === 'get' ? e.target.querySelector('input[name=returnUrl]')?.value : null;
        const stays = back && new URL(back, location.href).pathname === location.pathname;
        tap = shows ? { inFilter: true, fromSheet: true, at: Date.now() }
            : stays ? { [e.target.closest('[popover]') ? 'inSheet' : 'inSeg']: true, at: Date.now() } : null;
    }, true);

    const inView = el => {
        const r = el.getBoundingClientRect();
        return r.bottom > 0 && r.top < window.innerHeight && r.width > 0;
    };
    const photoName = 'recipe-photo';
    const named = () => document.querySelectorAll('[data-move-photo]');
    const name = el => { if (el) { el.style.viewTransitionName = photoName; el.dataset.movePhoto = ''; } };
    const unname = () => named().forEach(el => { el.style.viewTransitionName = ''; delete el.dataset.movePhoto; });
    // The photo's frame, not the bare image: the frame carries the fade into the page (a mask),
    // so the moving photo keeps it and never covers the title that sits on the faded part.
    const hero = () => document.querySelector('.recipe__hero')?.closest('.recipe-hero') ?? null;
    const thumbFor = path => [...document.querySelectorAll('.row img.row__thumb, .photo-card img.photo-card__img')]
        .find(img => img.closest('a')?.pathname === path && inView(img));

    // Recipe cards that are on both lists glide, so each has the same name before and after. Only
    // those on screen or up to half a screen away: a card pushed just past the edge still leaves by it.
    const cardNames = new Map();
    const nearView = el => {
        const { top, bottom, height } = el.getBoundingClientRect();
        return height > 0 && bottom > -window.innerHeight / 2 && top < window.innerHeight * 1.5;
    };
    const uncard = () => document.querySelectorAll('[data-move-card]').forEach(el => {
        el.style.viewTransitionName = '';
        delete el.dataset.moveCard;
    });
    const nameCards = () => {
        uncard();
        for (const card of document.querySelectorAll('.recipe-list > li')) {
            const path = card.querySelector('a[href]')?.pathname;
            if (!path || !nearView(card)) continue;
            if (!cardNames.has(path)) cardNames.set(path, `card-${cardNames.size}`);
            card.style.viewTransitionName = cardNames.get(path);
            card.dataset.moveCard = '';
        }
    };

    // "Kochen" grows into the cooking mode and the cooking mode shrinks back into it (prototype).
    const cookName = el => { if (el) { el.style.viewTransitionName = 'cook'; el.dataset.moveCook = ''; } };
    const uncookName = () => document.querySelectorAll('[data-move-cook]').forEach(el => { el.style.viewTransitionName = ''; delete el.dataset.moveCook; });
    const cookButton = () => document.querySelector('.section-dock__cook');

    const unadd = () => document.querySelectorAll('[data-forming], .scan-btn').forEach(el => { el.style.viewTransitionName = ''; });

    const finish = () => {
        unname();
        unadd();
        uncookName();
        uncard();
        running = null;
    };

    // Back and forward: the browser would scroll the leaving page to the old spot before its
    // picture is taken (the photo jumps out of view, the page slides in the wrong place). So the
    // spot is kept here per path and restored once the page that comes back is in.
    // Rows skipped far off screen (css/base/05-lists.css, [data-skip-far]) only have an estimated height, so the
    // same spot would show other rows on the way back: their heights are kept with the spot.
    // Blazor's patch drops them again (they are inline styles the server does not send), so every
    // load of the same page puts them back. Kept by row and not by position: a day can be gone
    // after a delete.
    const farRows = () => [...document.querySelectorAll('[data-skip-far] > :is(li, section)')];
    const rowKey = row => row.getAttribute('aria-labelledby') ?? row.querySelector('a[href]')?.pathname ?? '';
    const heightsKey = path => `dao-heights:${path}`;
    // What padding adds to a row's height, read once per container (all its rows share it).
    const roomReader = () => {
        const rooms = new Map();
        return row => {
            if (!rooms.has(row.parentElement)) {
                const style = getComputedStyle(row);
                rooms.set(row.parentElement, parseFloat(style.paddingTop) + parseFloat(style.paddingBottom));
            }
            return rooms.get(row.parentElement);
        };
    };
    const keepHeights = path => {
        const rows = farRows();
        try {
            if (rows.length === 0) { sessionStorage.removeItem(heightsKey(path)); return; }
            const roomOf = roomReader();
            const heights = rows.map(row => [rowKey(row), Math.round((row.getBoundingClientRect().height - roomOf(row)) * 100) / 100]);
            sessionStorage.setItem(heightsKey(path), JSON.stringify({ width: window.innerWidth, heights }));
        } catch { }
    };
    const restoreHeights = path => {
        try {
            const kept = JSON.parse(sessionStorage.getItem(heightsKey(path)) ?? 'null');
            if (kept?.width !== window.innerWidth) return;
            const heights = new Map(kept.heights);
            farRows().forEach(row => {
                const height = heights.get(rowKey(row));
                if (height > 0) row.style.containIntrinsicBlockSize = `auto ${height}px`;
            });
        } catch { }
    };
    const restoreSpot = (path, top) => {
        restoreHeights(path);
        window.scrollTo({ top, behavior: 'instant' });
        // A page still growing (lazy rows, images) cuts the spot short: try again for a moment,
        // unless the person scrolls meanwhile.
        const until = performance.now() + 600;
        let at = window.scrollY;
        const retry = () => {
            if (window.scrollY !== at || Math.abs(at - top) < 2 || performance.now() > until) return;
            window.scrollTo({ top, behavior: 'instant' });
            at = window.scrollY;
            requestAnimationFrame(retry);
        };
        requestAnimationFrame(retry);
    };
    const scrollKey = path => `dao-scroll:${path}`;
    const keepSpot = path => {
        try { sessionStorage.setItem(scrollKey(path), String(Math.round(window.scrollY))); } catch { }
        keepHeights(path);
    };
    const savedSpot = path => { try { return Number(sessionStorage.getItem(scrollKey(path))) || 0; } catch { return 0; } };
    const keepQuery = (path, search) => { try { sessionStorage.setItem(`dao-scroll-q:${path}`, search); } catch { } };
    const leftWith = path => { try { return sessionStorage.getItem(`dao-scroll-q:${path}`) ?? ''; } catch { return ''; } };
    let restoreTo = null;
    let leftPath = null; // the page the running navigation started on
    if (window.Blazor && 'scrollRestoration' in history) {
        history.scrollRestoration = 'manual';
        window.addEventListener('pagehide', () => keepSpot(location.pathname));
        const entry = performance.getEntriesByType?.('navigation')[0];
        if (entry && (entry.type === 'reload' || entry.type === 'back_forward') && !location.hash) {
            window.addEventListener('load', () => restoreSpot(location.pathname, savedSpot(location.pathname)), { once: true });
        }
    }

    // The page moves sideways only: two pages scrolled differently would otherwise also slide
    // up or down (the group morphs between their boxes). The group stays where the new page is
    // and the old picture keeps its height offset for the whole move.
    const keepLevel = transition => {
        const group = document.getAnimations().find(a => a.effect?.pseudoElement === '::view-transition-group(page)');
        const frames = group?.effect?.getKeyframes();
        if (!frames?.length || !frames[0].transform || !frames.at(-1).transform) return;
        const dy = new DOMMatrixReadOnly(frames[0].transform).m42 - new DOMMatrixReadOnly(frames.at(-1).transform).m42;
        const { duration } = group.effect.getTiming();
        group.cancel();
        if (Math.abs(dy) < 1) return;
        // Lives on <html>: it must end with this move, or it shifts the next one.
        const offset = document.documentElement.animate(
            { transform: [`translateY(${dy}px)`, `translateY(${dy}px)`] },
            { pseudoElement: '::view-transition-old(page)', duration, composite: 'add' });
        transition.finished.finally(() => offset.cancel());
    };

    // What an update waits for: the landing, but not longer than --nav-wait. After that there is
    // no move, and the late page must not name a photo nobody unnames.
    const untilLanded = (wait, arrange) => new Promise(resolve => {
        const timer = setTimeout(() => { wait.over = true; pending = null; resolve(); }, waitMs());
        pending = () => { clearTimeout(timer); arrange?.(); resolve(); };
    });
    const follow = (transition, wait) => {
        running = transition;
        transition.ready.then(() => { if (wait.over) transition.skipTransition(); else keepLevel(transition); }, () => { });
        transition.finished.finally(() => { if (running === transition) finish(); });
    };

    let pictured = false; // moveTo below has already taken the old page's picture
    let changed = false; // the running navigation leads to another page
    const start = () => {
        const from = shownPath;
        const to = location.pathname;
        const recentTap = tap && Date.now() - tap.at < 1000 ? tap : null;
        // Blazor can announce the navigation from its own popstate listener, before ours ran:
        // the event being handled tells it too.
        const traversed = popped || window.event?.type === 'popstate';
        // The recipe a person waited for takes the place of its forming card (js/import-activity.js).
        const landing = window.dao?.landing ?? false;
        if (window.dao) window.dao.landing = false;
        const move = landing ? 'land' : pageMove(from, to, { popped: traversed, inBars: recentTap?.inBars ?? false, inTabs: recentTap?.inTabs ?? false, inSeg: recentTap?.inSeg ?? false, inSheet: recentTap?.inSheet ?? false, inTheme: recentTap?.inTheme ?? false, inBack: recentTap?.inBack ?? false, inSub: recentTap?.inSub ?? false, inFilter: (recentTap?.inFilter ?? false) && location.search !== shownSearch });
        if (history.scrollRestoration === 'manual') {
            keepSpot(from);
            keepQuery(from, shownSearch);
            leftPath = from;
            // Back, forward and a tab keep their place (iOS: every tab keeps its state); a tab only
            // when its page was left as the tab opens it, not filtered: else the tab starts at the top.
            const tab = recentTap?.inTabs ?? false;
            const sameTab = tab && leftWith(to) === location.search;
            restoreTo = traversed || sameTab ? savedSpot(to) : tab ? 0 : null;
        }
        popped = false;
        tap = null;
        shownPath = to;
        shownSearch = location.search;
        changed = from !== to;
        if (pictured) { pictured = false; return; }
        // A swipe back (js/swipe-back.js) has already moved the page away.
        if (move === 'none' || !canMove() || window.dao?.swipedBack) return;

        running?.skipTransition();
        // The list thumbnail (or shelf photo, 49h) grows into the recipe photo, and shrinks back into it.
        const thumb = recentTap?.row?.querySelector('img.row__thumb, img.photo-card__img');
        const growing = move === 'forward' && thumb && inView(thumb) && !reduced();
        if (growing) name(thumb);
        const settling = move === 'land' && !reduced() && document.querySelector('[data-forming-photo]');
        if (settling) name(settling);
        // Going on shrinks the forming card into the round button, a tap on its ring opens it again.
        const card = !reduced() && move !== 'land' ? document.querySelector('[data-forming]') : null;
        const ring = !reduced() && recentTap?.link?.matches('.scan-btn[data-import="adding"]') ? recentTap.link : null;
        if (card ?? ring) (card ?? ring).style.viewTransitionName = 'adding';
        const shrinking = move === 'back' && hero() && inView(hero()) && !reduced();
        if (shrinking) name(hero());

        const fromButton = recentTap?.link?.closest('.section-dock__cook');
        const morph = !reduced() && ((move === 'rise' && fromButton && inView(fromButton))
            || (move === 'sink' && document.querySelector('.cook') !== null));
        // The whole page of the cooking mode grows, not just its column: its bars come along.
        if (morph) cookName(move === 'rise' ? fromButton : document.querySelector('.main'));

        const reflow = move === 'filter' && !reduced();
        if (reflow) nameCards();

        let early = false;
        const wait = {};
        const update = () => early ? undefined : untilLanded(wait, () => {
            unname();
            if ((growing || settling) && hero()) name(hero());
            if (card ?? ring) {
                unadd();
                const end = document.querySelector(card ? '.scan-btn[data-import="adding"]' : '[data-forming]');
                if (end) end.style.viewTransitionName = 'adding';
            }
            if (shrinking) name(thumbFor(from));
            // Set on the new page: the landing replaces the attributes of <html>.
            if (move === 'theme') {
                document.documentElement.style.setProperty('--wipe-x', `${recentTap.x}px`);
                document.documentElement.style.setProperty('--wipe-y', `${recentTap.y}px`);
            }
            if (reflow) nameCards();
            if (morph) {
                uncookName();
                cookName(move === 'rise' ? document.querySelector('.main') : cookButton());
            }
        });
        const types = [reduced() ? 'fade' : morph ? (move === 'rise' ? 'cook' : 'uncook') : move];
        if (reflow && recentTap.fromSheet) types.push('from-sheet');
        if (card ?? ring) types.push(card ? 'stow' : 'unstow');
        const transition = document.startViewTransition({ update, types });
        // A stored page can land before the browser has taken its picture of the old one and
        // called `update`. There is nothing left to move from, and waiting for a landing that
        // is already over would freeze the screen for the whole --nav-wait.
        pending = () => { early = true; transition.skipTransition(); };
        follow(transition, wait);
    };

    // The app changes the page by itself (js/in-store.js). Unlike after a tap, nobody waits for the
    // answer, so the old page's picture is taken first: even a stored page cannot land before it.
    const moveTo = path => {
        const from = location.pathname;
        const move = pageMove(from, path);
        if (move === 'none' || !canMove()) { Blazor.navigateTo(path); return; }
        running?.skipTransition();
        const wait = {};
        const transition = document.startViewTransition({
            types: [reduced() ? 'fade' : move],
            update: () => {
                if (location.pathname !== from) return undefined; // tapped away in the meantime
                const landing = untilLanded(wait);
                pictured = true;
                Blazor.navigateTo(path);
                return landing;
            },
        });
        follow(transition, wait);
    };

    const endMotion = selector => document.getAnimations()
        .filter(a => a.effect?.target instanceof Element && a.effect.target.matches(selector))
        .forEach(a => a.finish());

    const landed = () => {
        shownPath = location.pathname;
        shownSearch = location.search;
        if (restoreTo !== null && !location.hash) restoreSpot(location.pathname, restoreTo);
        restoreTo = null;
        const done = pending;
        pending = null;
        done?.();
        // Blazor's patch can turn an element of the old page into a closed sheet of the new one,
        // which would then be seen closing. During a move the stylesheet prevents that; a landing
        // without one ends it here, before the next frame is painted.
        if (changed) endMotion('.sheet[popover]:not(:popover-open)');
        changed = false;
    };

    if (window.Blazor) {
        window.dao.moveTo = moveTo;
        // js/app.js scrolls to the old spot before landed() runs: it asks for the heights first.
        window.dao.keepRows = () => { if (leftPath === location.pathname) restoreHeights(leftPath); };
        Blazor.addEventListener('enhancednavigationstart', start);
        Blazor.addEventListener('enhancedload', landed);
    }

    // A form inside an open sheet keeps the sheet open across the re-render (js/app.js reopens
    // it); neither it nor the people in it (recipe-list-head.css) move in again then. Its motion is finished before the next frame is painted.
    let sheetStill = false;
    document.addEventListener('submit', e => {
        sheetStill = e.target instanceof Element && !!e.target.closest('[popover]');
    }, true);
    window.Blazor?.addEventListener('enhancedload', () => {
        if (!sheetStill) return;
        sheetStill = false;
        endMotion('.sheet[popover], .person-pick');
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
