// Loading without jumps (wish 49j, css/calm-loading.css). Progressive: without this script
// photos simply appear and lists update as before.
//  - Photos (recipe thumbnails in lists, own photos on the recipe page): one that is still on its way
//    shows the calm placeholder and fades in once. A photo already shown in this tab (going
//    back, a filter change, the next visit to the recipe) is simply there: the service worker
//    keeps it cached (sw.js), so it never fades or pulses a second time.
//  - Results ([data-results]) that a same-page update is replacing (a filter chip, sort, a
//    filter form) stay in place and only dim until the new ones are there.
// Delegated and observed, so it survives Blazor's enhanced navigation.
(() => {
    // The recipe page's big photo has its own tinted place and scroll motion (css/recipe-hero.css).
    const PHOTOS = 'img.row__thumb, .media__photos img, img[data-calm-photo]';
    const KEY = 'dao-photos-seen';
    const MAX_SEEN = 400;

    const readSeen = () => {
        try { return JSON.parse(sessionStorage.getItem(KEY) ?? '[]'); } catch { return []; }
    };
    const seen = new Set(readSeen());
    const remember = src => {
        if (!src || seen.has(src)) return;
        seen.add(src);
        try { sessionStorage.setItem(KEY, JSON.stringify([...seen].slice(-MAX_SEEN))); } catch { /* storage full or off: memory only */ }
    };

    const settle = img => img.removeAttribute('data-photo');

    const watch = img => {
        if (img.dataset.photo !== undefined) return;
        const src = img.currentSrc || img.src;
        if (img.complete) {
            if (img.naturalWidth > 0) remember(src);
            return;
        }
        if (seen.has(src)) return; // cached: it appears at once, no placeholder
        img.dataset.photo = 'wait';
        img.addEventListener('load', () => {
            remember(img.currentSrc || img.src);
            img.dataset.photo = 'in';
            img.addEventListener('animationend', () => settle(img), { once: true });
        }, { once: true });
        img.addEventListener('error', () => settle(img), { once: true });
    };

    const scan = root => {
        if (!(root instanceof Element)) return;
        if (root.matches(PHOTOS)) watch(root);
        root.querySelectorAll(PHOTOS).forEach(watch);
    };

    // Mutation callbacks run before the next paint, so a new photo never shows an empty
    // frame before its placeholder. Blazor may also keep an <img> and only change its src.
    new MutationObserver(records => {
        for (const r of records) {
            if (r.type === 'attributes') scan(r.target);
            else r.addedNodes.forEach(scan);
        }
    }).observe(document.documentElement, { childList: true, subtree: true, attributes: true, attributeFilter: ['src'] });
    scan(document.body);

    // Same-page updates keep the old results until the new ones are there.
    let staleTimer;
    const unstale = () => {
        clearTimeout(staleTimer);
        document.querySelectorAll('[data-results][data-stale]').forEach(el => el.removeAttribute('data-stale'));
    };
    const stale = () => {
        const lists = document.querySelectorAll('[data-results]');
        if (lists.length === 0) return;
        lists.forEach(el => el.setAttribute('data-stale', ''));
        clearTimeout(staleTimer);
        staleTimer = setTimeout(unstale, 10000); // never left dimmed if the answer is lost
    };
    const samePage = url => url.origin === location.origin && url.pathname === location.pathname
        && url.search !== location.search;

    // Capture phase: Blazor's enhanced navigation takes the click (preventDefault) first.
    document.addEventListener('click', e => {
        if (e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        const link = e.target instanceof Element ? e.target.closest('a[href]') : null;
        // The filter sheet's reset clears the sheet in place (js/filter-sheet.js): nothing loads.
        if (!link || link.target || link.hasAttribute('download') || link.hasAttribute('data-filter-reset')) return;
        if (samePage(new URL(link.href, location.href))) stale();
    }, true);
    document.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || form.method !== 'get') return;
        if (new URL(form.action, location.href).pathname === location.pathname) stale();
    });

    window.Blazor?.addEventListener('enhancedload', unstale);
    window.addEventListener('pageshow', unstale);
})();
