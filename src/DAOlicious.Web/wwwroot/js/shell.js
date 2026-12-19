// App shell (ADR 0085, plan redesign R3, css/shell.css). Two small jobs, both pure
// presentation: (1) once the page's large title has scrolled under the top bar, its text
// shows as the compact title there (html[data-edge-title]); (2) on phones, scrolling down a
// long page shrinks the tab bar to one round button (html[data-tabbar="min"]), scrolling up
// or tapping it brings it back. Survives enhanced navigation.
(() => {
    const root = document.documentElement;
    const phone = matchMedia('(max-width: 47.99rem)');
    let watcher = null;

    const watchTitle = () => {
        watcher?.disconnect();
        delete root.dataset.edgeTitle;
        const slot = document.querySelector('[data-edge-title]');
        const title = document.querySelector('.main h1');
        if (!slot || !title) return;
        slot.textContent = title.textContent.trim();
        const bar = document.querySelector('.topbar');
        const top = bar ? bar.getBoundingClientRect().height : 0;
        watcher = new IntersectionObserver(([entry]) => {
            const gone = !entry.isIntersecting && entry.boundingClientRect.top < top;
            if (gone) root.dataset.edgeTitle = ''; else delete root.dataset.edgeTitle;
        }, { rootMargin: `-${Math.round(top)}px 0px 0px 0px` });
        watcher.observe(title);
    };

    let lastY = window.scrollY;
    let minAt = 0;
    const setMin = min => {
        if (min === (root.dataset.tabbar === 'min')) return;
        if (min) { root.dataset.tabbar = 'min'; minAt = window.scrollY; } else delete root.dataset.tabbar;
    };
    const onScroll = () => {
        const y = window.scrollY;
        const down = y > lastY;
        lastY = y;
        // Only where a tab is active: the round button shows that place's icon.
        if (!phone.matches || !document.querySelector('.tabbar .nav-item.active')) { setMin(false); return; }
        if (root.dataset.tabbar === 'min' && down) minAt = Math.max(minAt, y);
        if (down && y > 160) setMin(true);
        else if ((!down && y < minAt - 40) || y < 60) setMin(false);
    };

    // A tap on the shrunken bar opens it instead of reloading the place you are in.
    document.addEventListener('click', event => {
        if (root.dataset.tabbar !== 'min' || !phone.matches) return;
        const bar = event.target instanceof Element ? event.target.closest('.tabbar') : null;
        if (!bar) return;
        event.preventDefault();
        setMin(false);
    }, true);

    window.addEventListener('scroll', onScroll, { passive: true });
    phone.addEventListener('change', () => setMin(false));
    const reset = () => { setMin(false); lastY = window.scrollY; watchTitle(); };
    document.addEventListener('DOMContentLoaded', reset);
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', reset));
    if (document.readyState !== 'loading') reset();
})();
