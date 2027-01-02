// The camera takes the photo by itself (ADR 0095, item 16): when a page of writing is held still, a ring
// fills around the shutter and then the shutter is pressed. The running picture is only looked at here
// on the device (js/pages/scan-calm.js); what leaves it is the one photo, as with a tap.
// Moving away stops the ring. A code in the picture goes first (js/pages/scanner.js).
// A page that keeps the camera open takes the photo its own way by cancelling `dao:still`.
(() => {
    const everyMs = 300;
    const settleMs = 600; // still for this long before anything shows
    const ringMs = 900; // like --dur-hold in css/tokens.css
    const calm = 3; // two looks at a hand-held page differ less than this
    const other = 8; // another page or place differs more than this
    const codeMs = 1500;
    const [most, withinMs] = [6, 10 * 60_000];

    let timer = null;
    let before = null; // the look before this one
    let held = null; // { look, since, missed }
    let taken = null; // the look at the last photo: the same page is not taken twice
    let hintBefore = '';
    const times = [];

    // The reader on the server takes seconds to start, so it starts before there is a photo. It ends
    // by itself soon after, and a photo is read without it as well.
    const wakeEveryMs = 20_000;
    let woken = -Infinity;
    const wakeReader = () => {
        if (performance.now() - woken < wakeEveryMs) return;
        woken = performance.now();
        fetch('/scan/ready', { method: 'POST', credentials: 'same-origin' }).catch(() => { /* offline */ });
    };
    let seenView = null;

    const viewNow = () => {
        const view = document.querySelector('[data-scan-any] [data-scan-view]:not([hidden], [data-found])');
        const video = view?.querySelector('video');
        const shutter = view?.querySelector('[data-scan-shutter]');
        return shutter && video?.srcObject?.active && !window.dao.scanPaused && document.visibilityState === 'visible'
            ? { view, video, shutter } : null;
    };

    const isInSight = view => {
        const box = view.getBoundingClientRect();
        const seen = Math.min(box.bottom, window.innerHeight) - Math.max(box.top, 0);
        return seen > box.height * 0.7;
    };

    // On a walk along the shelves js/pages/scan-keep.js takes the stills.
    const isBusy = () => document.activeElement?.matches('input, textarea')
        || Boolean(document.querySelector(':popover-open, [data-keep-stock]:not([hidden])'));

    const showRing = (view, on) => {
        if (view.hasAttribute('data-steady') === on) return;
        view.toggleAttribute('data-steady', on);
        if (on) wakeReader();
        const hint = view.querySelector('[data-scan-hint]');
        if (!hint) return;
        if (on) hintBefore = hint.textContent;
        hint.textContent = on ? hint.dataset.textSteady : hintBefore;
    };

    const mayTake = now => {
        while (times.length && now - times[0] > withinMs) times.shift();
        return times.length < most;
    };

    const letGo = () => {
        held = null;
        document.querySelectorAll('[data-steady]').forEach(view => showRing(view, false));
    };

    const look = async mine => {
        const at = viewNow();
        if (!at || !window.dao.lookAt || !isInSight(at.view) || isBusy()) {
            before = null;
            letGo();
            return;
        }
        if (at.view !== seenView) { seenView = at.view; wakeReader(); }
        const now = performance.now();
        // Full screen, the controls cover the lower end: the middle is looked at, in the shape the check was set on.
        const seen = await window.dao.lookAt(at.video, Math.max(3 / 4, at.view.clientWidth / at.view.clientHeight));
        if (mine !== round) return;
        if (!seen) { before = null; letGo(); return; }
        // Closed, covered or answered while the picture was looked at.
        if (viewNow()?.view !== at.view || isBusy()) { before = null; letGo(); return; }
        const apart = window.dao.lookDiffers;
        const isStill = before && apart(before, seen) < calm && (!held || apart(held.look, seen) < 2 * calm);
        before = seen;
        const isNew = !taken || apart(taken, seen) > other;
        if (!isStill || !isNew || now - (window.dao.codeSeenAt ?? -Infinity) < codeMs || !mayTake(now)) {
            letGo();
            return;
        }
        // One look may miss the letters: a reflection, the camera finding its focus.
        const missed = seen.written ? 0 : (held?.missed ?? 1) + 1;
        if (missed > 1) { letGo(); return; }
        held = { look: held?.look ?? seen, since: held?.since ?? now, missed };
        const since = now - held.since;
        if (since >= settleMs) showRing(at.view, true);
        if (since < settleMs + ringMs || missed) return;
        letGo();
        taken = seen;
        times.push(now);
        if (!at.view.dispatchEvent(new CustomEvent('dao:still', { bubbles: true, cancelable: true }))) return;
        navigator.vibrate?.(30);
        at.shutter.click();
    };

    let round = 0; // a new page starts its own; the look of the one before no longer counts
    const watch = async () => {
        const mine = ++round;
        clearTimeout(timer);
        if (!document.querySelector('[data-scan-any] [data-scan-shutter]')) { before = null; letGo(); return; }
        try { await look(mine); } catch { before = null; letGo(); } // the shutter still works by hand
        if (mine !== round) return;
        timer = setTimeout(watch, everyMs);
    };

    // A photo taken by hand counts as well: coming back to the same page must not take it again.
    document.addEventListener('click', e => {
        if (e.target instanceof Element && e.target.closest('[data-scan-files]')) wakeReader();
        if (e.target instanceof Element && e.target.closest('[data-scan-shutter]') && before) taken = before;
    }, true);
    window.Blazor?.addEventListener('enhancedload', watch);
    watch();
})();
