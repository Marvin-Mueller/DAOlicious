// Feedback while the server answers, so a tap never looks ignored:
//  - a link or a form that takes longer than PENDING_MS shows a thin progress line at the top;
//  - while the server restarts (a deploy swaps the single machine), the service worker
//    (sw.js) retries the request and says 'restarting': a "Reconnecting…" pill appears and
//    the form stays busy instead of reporting "failed" after 10 s; 'restarted' hides it.
// Without JavaScript or the service worker everything works as before, just without hints.
(() => {
    const PENDING_MS = 300;
    const RESTART_BUSY_MS = 50000;
    let pendingTimer;

    const root = document.documentElement;
    const bar = () => document.querySelector('[data-reconnect-bar]');

    const start = () => {
        clearTimeout(pendingTimer);
        pendingTimer = setTimeout(() => root.classList.add('dao-pending'), PENDING_MS);
    };
    const done = () => {
        clearTimeout(pendingTimer);
        root.classList.remove('dao-pending');
        const el = bar();
        if (el) el.hidden = true;
    };

    // A same-origin link that Blazor will fetch (not a new tab, download, anchor on this page).
    document.addEventListener('click', e => {
        if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        const a = e.target instanceof Element ? e.target.closest('a[href]') : null;
        if (!a || a.origin !== location.origin || a.target || a.hasAttribute('download')) return;
        if (a.pathname === location.pathname && a.search === location.search && a.hash) return;
        start();
    });
    // app.js (capture phase) marks a form busy when it really goes out; Blazor's enhanced
    // forms cancel the native submit, so defaultPrevented says nothing here.
    document.addEventListener('submit', e => { if (e.target.getAttribute?.('aria-busy') === 'true') start(); });

    navigator.serviceWorker?.addEventListener('message', e => {
        const type = e.data?.type;
        if (type === 'restarting') {
            const el = bar();
            if (el) el.hidden = false;
            window.dao?.holdBusy?.(RESTART_BUSY_MS);
        } else if (type === 'restarted') {
            const el = bar();
            if (el) el.hidden = true;
        }
    });

    window.Blazor?.addEventListener('enhancedload', done);
    window.addEventListener('pageshow', done);
})();

// How fast the page felt in this browser, for /ops/status next to the server time
// (Operations/WebVitals.cs): Largest Contentful Paint of the full load, the slowest tap
// (Interaction to Next Paint) and the layout shift without input. Sent without ids or cookies
// beyond the sign-in, once per page: when it is hidden or left, and before an enhanced
// navigation moves on (LCP only exists for the full load). Browsers without these entry
// types (older Safari) send what they have, or nothing.
(() => {
    if (!('PerformanceObserver' in window) || !navigator.sendBeacon) return;
    // Before sign-in /ops answers 401 and the server would not keep the numbers anyway.
    const signedOut = () => /^\/(sign-in|invite)(\/|$)/.test(location.pathname);
    const first = location.pathname;
    let view = { path: first, lcp: null, inp: null, cls: null };

    const watch = (type, onEntry, options = {}) => {
        try {
            new PerformanceObserver(list => list.getEntries().forEach(onEntry)).observe({ type, buffered: true, ...options });
        } catch { /* entry type not supported here */ }
    };
    watch('largest-contentful-paint', e => { if (view.path === first) view.lcp = e.startTime; });
    watch('layout-shift', e => { if (!e.hadRecentInput) view.cls = (view.cls ?? 0) + e.value; });
    watch('event', e => { if (e.interactionId) view.inp = Math.max(view.inp ?? 0, e.duration); }, { durationThreshold: 40 });

    const send = () => {
        const { path, lcp, inp, cls } = view;
        if ((lcp === null && inp === null && cls === null) || signedOut(path)) return;
        const round = v => (v === null ? null : Math.round(v * 1000) / 1000);
        navigator.sendBeacon('/ops/vitals', new Blob(
            [JSON.stringify({ path, lcp: round(lcp), inp: round(inp), cls: round(cls) })],
            { type: 'application/json' }));
        view = { path, lcp: null, inp: null, cls: null };
    };

    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'hidden') send(); });
    window.addEventListener('pagehide', send);
    window.Blazor?.addEventListener('enhancedload', () => {
        if (location.pathname === view.path) return;
        send();
        view = { path: location.pathname, lcp: null, inp: null, cls: null };
    });
})();
