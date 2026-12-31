// Feedback while the server answers, so a tap never looks ignored:
//  - a link or a form that takes longer than PENDING_MS shows a thin progress line at the top;
//  - while the server restarts (a deploy swaps the single machine), the service worker
//    (sw.js) retries the request and says 'restarting': a "Reconnecting…" pill appears and
//    the form stays busy instead of reporting "failed" after 10 s; 'restarted' hides it;
//  - a page that gets no answer at all for a few seconds ('silent') does the same.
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

    window.dao.pending = { start, done }; // js/opening.js: a tap that waits for the page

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
        if (type === 'restarting' || type === 'silent') {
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
// navigation moves on (LCP only exists for the full load). The opening of the installed
// app is a report of its own, sent as soon as it is measured. Browsers without these entry
// types (older Safari) send what they have, or nothing.
(() => {
    if (!('PerformanceObserver' in window) || !navigator.sendBeacon) return;
    // Before sign-in /ops answers 401 and the server would not keep the numbers anyway.
    const signedOut = path => /^\/(sign-in|invite)(\/|$)/.test(path);
    const first = location.pathname;
    const FAST_TAP_MS = 40;
    const viewOf = path => ({ path, lcp: null, inp: null, cls: null, tapped: false });
    let view = viewOf(first);

    // Marked by the server when the page woke it (MachineWake.cs) and by the service worker when it
    // gave up waiting and showed its copy (sw.js, afterWaiting); neither wait is the page's.
    const cold = performance.getEntriesByType?.('navigation')[0]?.serverTiming?.some(t => t.name === 'cold') ?? false;

    const watch = (type, onEntry, options = {}) => {
        try {
            const observer = new PerformanceObserver(list => list.getEntries().forEach(onEntry));
            observer.observe({ type, buffered: true, ...options });
            return () => observer.takeRecords().forEach(onEntry);
        } catch { return () => {}; } // entry type not supported here
    };
    watch('largest-contentful-paint', e => { if (view.path === first) view.lcp = e.startTime; });
    watch('layout-shift', e => { if (!e.hadRecentInput) view.cls = (view.cls ?? 0) + e.value; });
    const flushTaps = watch('event', e => { if (e.interactionId) view.inp = Math.max(view.inp ?? 0, e.duration); }, { durationThreshold: FAST_TAP_MS });
    // The browser reports no tap faster than the threshold. Such a view still has to count, with
    // the threshold as upper bound, or the percentile would cover the slow views only.
    if (PerformanceObserver.supportedEntryTypes?.includes('event')) {
        ['click', 'keydown'].forEach(type => document.addEventListener(type, e => { if (e.isTrusted) view.tapped = true; }, { capture: true, passive: true }));
    }

    const send = () => {
        flushTaps();
        const { path, lcp, cls } = view;
        const inp = view.inp ?? (view.tapped ? FAST_TAP_MS : null);
        // A beacon is never sent again, so without a connection it would only be an error in the console.
        if (!navigator.onLine || (lcp === null && inp === null && cls === null) || signedOut(path)) return;
        const round = v => (v === null ? null : Math.round(v * 1000) / 1000);
        navigator.sendBeacon('/ops/vitals', new Blob(
            [JSON.stringify({ path, lcp: round(lcp), inp: round(inp), cls: round(cls), cold: cold && lcp !== null })],
            { type: 'application/json' }));
        view = viewOf(path);
    };

    // Opening the installed app is a full load from the home screen: report once where its time went
    // (first byte, first paint, page ready), so a slow start can be told apart into a machine
    // waking up, the network and the page's own files. sessionStorage lives as long as the opened
    // app, so later full loads in it (a reload, another language) are no opening.
    const OPENED_KEY = 'dao-opened';
    const PAINT_WAIT_MS = 5000;
    const opensApp = () => {
        if (navigator.standalone !== true && !matchMedia('(display-mode: standalone)').matches) return false;
        try {
            if (sessionStorage.getItem(OPENED_KEY)) return false;
            sessionStorage.setItem(OPENED_KEY, '1');
            return true;
        } catch { return false; } // no storage: rather no reading than one for every load
    };
    let sendLaunch = () => {};
    const timing = performance.getEntriesByType?.('navigation')[0];
    // opensApp first: an app opened on the sign-in page is open too, so a load after it is no opening.
    if (timing && opensApp() && !signedOut(first)) {
        const ms = v => (v > 0 ? Math.round(v) : null);
        let fcp = null;
        let loaded = document.readyState === 'complete';
        sendLaunch = () => {
            sendLaunch = () => {};
            navigator.sendBeacon('/ops/vitals', new Blob(
                [JSON.stringify({ path: first, launch: { ttfb: ms(timing.responseStart), fcp: ms(fcp), ready: ms(timing.domContentLoadedEventEnd), type: timing.type } })],
                { type: 'application/json' }));
        };
        // The browser may add the paint entry only after load, so both are waited for; without a
        // paint entry the report goes out after a while, or when the app is left (below).
        const whenComplete = () => { if (loaded && fcp !== null) sendLaunch(); };
        watch('paint', e => { if (e.name === 'first-contentful-paint') { fcp = e.startTime; whenComplete(); } });
        const onLoad = () => { loaded = true; whenComplete(); setTimeout(() => sendLaunch(), PAINT_WAIT_MS); };
        if (loaded) onLoad(); else window.addEventListener('load', () => setTimeout(onLoad, 0), { once: true });
    }

    const leave = () => { sendLaunch(); send(); };
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'hidden') leave(); });
    window.addEventListener('pagehide', leave);
    window.Blazor?.addEventListener('enhancedload', () => {
        if (location.pathname === view.path) return;
        send();
        view = viewOf(location.pathname);
    });
})();
