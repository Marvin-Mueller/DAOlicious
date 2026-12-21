// Scripts only one page needs (js/pages/) load on demand: an element on the page names its script
// in data-page-script, and it is fetched once, on a full load or after an enhanced navigation.
// Such a script finds its element already there, so it starts itself when it runs.
(() => {
    const loaded = new Set();
    const load = src => {
        if (loaded.has(src)) return;
        loaded.add(src);
        const script = document.createElement('script');
        script.src = src;
        // Offline and not stored: the next page load tries again.
        script.onerror = () => { loaded.delete(src); script.remove(); };
        document.head.append(script);
    };
    const scan = () => document.querySelectorAll('[data-page-script]').forEach(el => load(el.dataset.pageScript));

    window.Blazor?.addEventListener('enhancedload', scan);
    scan();
})();
