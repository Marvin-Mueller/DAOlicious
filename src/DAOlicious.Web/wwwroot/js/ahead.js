// Pages loaded ahead (ADR 0089 point 6): once a page is up and the browser has nothing to do,
// the service worker is asked to fetch the tabs and the recipes on screen, so the next tap
// opens a stored page (wwwroot/sw.js, "Pages loaded ahead", which skips what it holds).
// A finger on a link starts its fetch before the tap is over.
// Off with Save-Data, offline, in a hidden page, and after MAX_PER_VIEW pages per page view.
(() => {
    const worker = 'serviceWorker' in navigator ? navigator.serviceWorker : null;
    if (!worker || typeof IntersectionObserver !== 'function') return;

    const MAX_PER_VIEW = 20;
    const MAX_VISIBLE = 8;
    const CALM_MS = 400; // recipes flying past while scrolling are not worth a request

    const allowed = () => worker.controller && navigator.onLine && !navigator.connection?.saveData
        && document.visibilityState === 'visible';
    const address = a => a.origin === location.origin && !a.target && !a.hasAttribute('download') ? a.pathname + a.search : null;
    const here = () => location.pathname + location.search;
    const whenIdle = work => (window.requestIdleCallback ? requestIdleCallback(work, { timeout: 2000 }) : setTimeout(work, 200)); // Safari has none

    let asked = new Set();
    let view = '';
    const ask = (paths, press) => {
        // A pressed link may still wait in the worker's queue: say so again, it costs nothing.
        const again = press ? paths.filter(p => asked.has(p)) : [];
        const fresh = paths.filter(p => p && !asked.has(p) && p !== here())
            .slice(0, MAX_PER_VIEW - asked.size);
        const wanted = [...again, ...fresh];
        if (!wanted.length || !allowed()) return;
        wanted.forEach(p => asked.add(p));
        window.dao.tellWorker({ type: 'ahead', paths: wanted, press });
    };

    const visible = new Set();
    const observer = new IntersectionObserver(entries => {
        entries.forEach(({ target, isIntersecting }) => (isIntersecting ? visible.add(target) : visible.delete(target)));
        warmSoon();
    });

    const warm = () => {
        const tabs = [...document.querySelectorAll('.tabbar a[href], .today-places a[href]')].map(address);
        const recipes = [...visible].filter(a => a.isConnected && /^\/recipe\/[^/]+$/.test(a.pathname)).map(address);
        ask([...new Set([...tabs, ...[...new Set(recipes)].slice(0, MAX_VISIBLE)])], false);
    };
    let timer;
    const warmSoon = () => {
        clearTimeout(timer);
        timer = setTimeout(() => whenIdle(warm), CALM_MS);
    };

    const arm = () => {
        // An in-place refresh (a running import asks every few seconds) is still the same view.
        if (view !== here()) asked = new Set();
        view = here();
        visible.clear();
        observer.disconnect();
        document.querySelectorAll('main a[href^="/recipe/"]').forEach(a => observer.observe(a));
        warmSoon();
    };

    document.addEventListener('pointerdown', e => {
        const link = e.isPrimary && e.button === 0 && !e.ctrlKey && !e.metaKey && e.target instanceof Element ? e.target.closest('a[href]') : null;
        if (link) ask([address(link)], true);
    }, { capture: true, passive: true });

    Blazor.addEventListener('enhancedload', arm);
    document.addEventListener('visibilitychange', warmSoon);
    window.addEventListener('online', warmSoon);
    // The first visit: the worker takes over only after the page is up.
    worker.addEventListener('controllerchange', warmSoon);
    if (document.readyState === 'complete') arm();
    else window.addEventListener('load', arm, { once: true });
})();
