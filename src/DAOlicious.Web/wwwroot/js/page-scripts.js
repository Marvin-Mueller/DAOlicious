// Scripts only one page needs (js/pages/) load on demand: an element on the page names its script
// in data-page-script, and it is fetched once, on a full load or after an enhanced navigation.
// Such a script finds its element already there, so it starts itself when it runs.
(() => {
    const loaded = new Set();
    // Without the fingerprint: after a deploy the open app must not start a second copy.
    const nameOf = src => src.replace(/\.[a-z0-9]{8,}(?=\.js$)/, '');
    const load = src => {
        const name = nameOf(src);
        if (loaded.has(name)) return;
        loaded.add(name);
        const script = document.createElement('script');
        script.src = src;
        script.async = false; // in the order of the page: one may use what another provides
        // Offline and not stored: the next page load tries again.
        script.onerror = () => { loaded.delete(name); script.remove(); };
        document.head.append(script);
    };
    const scan = () => document.querySelectorAll('[data-page-script]').forEach(el => load(el.dataset.pageScript));

    window.Blazor?.addEventListener('enhancedload', scan);
    scan();
})();
