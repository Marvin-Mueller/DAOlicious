// App shell (ADR 0085, docs/features/redesign.md, css/shell.css). Two small jobs, both pure
// presentation: (1) once the page's large title has scrolled under the top bar, its text
// shows as the compact title there (html[data-edge-title]); (2) on phones, scrolling down a
// long page shrinks the tab bar to one round button (html[data-tabbar="min"]). As on the
// prototype it opens again on a tap, when scrolled back up to 40 px above where it shrank,
// or near the top. While shrunk, a round search button
// floats at the right and opens into a field. (3) Tapping the tab you are on scrolls to the
// top. (4) The settings' back button leads to the page they were opened from.
// Survives enhanced navigation.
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
        // The large title shares the bar's line (css/shell.css), so it counts as gone once
        // its lower half has passed the middle of the bar.
        const bar = document.querySelector('.topbar');
        const top = bar ? bar.getBoundingClientRect().height / 2 : 0;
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
        if (min) { root.dataset.tabbar = 'min'; minAt = window.scrollY; } else { delete root.dataset.tabbar; closeSearch(); }
    };

    const search = () => document.querySelector('[data-fsearch]');
    const closeSearch = () => {
        const form = search();
        if (!form) return;
        form.classList.remove('is-open');
        form.querySelector('input').tabIndex = -1;
    };
    document.addEventListener('click', event => {
        const btn = event.target instanceof Element ? event.target.closest('[data-fsearch-btn]') : null;
        if (!btn) return;
        const form = btn.closest('form');
        const input = form.querySelector('input');
        if (form.classList.contains('is-open') && input.value.trim()) { form.requestSubmit(); return; }
        form.classList.add('is-open');
        input.tabIndex = 0;
        // Inside the tap, so iOS opens the keyboard.
        input.focus({ preventScroll: true });
    });
    // On the recipe list the search keeps the list's other choices (sort, filters, "Zeigen").
    document.addEventListener('submit', event => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement) || !form.matches('[data-fsearch]')) return;
        form.querySelectorAll('[data-fsearch-carry]').forEach(el => el.remove());
        const finder = document.querySelector('form[data-filter-form]');
        if (!finder) return;
        for (const [name, value] of new FormData(finder)) {
            if (name === 'q' || typeof value !== 'string') continue;
            const hidden = document.createElement('input');
            hidden.type = 'hidden';
            hidden.name = name;
            hidden.value = value;
            hidden.dataset.fsearchCarry = '';
            form.append(hidden);
        }
    }, true);
    const onScroll = () => {
        const y = window.scrollY;
        if (y > 4) root.dataset.scrolled = ''; else delete root.dataset.scrolled;
        const down = y > lastY;
        lastY = y;
        // Only where a tab is active: the round button shows that place's icon.
        if (!phone.matches || !document.querySelector('.tabbar .nav-item.active')) { setMin(false); return; }
        // The bottom rubber band (iOS) scrolls up by itself: not a scroll up.
        if (!down && y + window.innerHeight >= document.documentElement.scrollHeight - 2) return;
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

    // Tapping the tab you are on scrolls its page to the top instead of loading it again (iOS).
    // On a page below the tab (aria-current "true") or a filtered one (a query) the link goes to
    // the tab's plain root as usual: the second tap returns to where the tab starts. Capture on
    // window, ahead of Blazor's own link handling; the shrunken bar keeps its own tap (above).
    window.addEventListener('click', event => {
        const tab = event.target instanceof Element ? event.target.closest('.nav-item[aria-current="page"]') : null;
        if (!tab || event.defaultPrevented || event.metaKey || event.ctrlKey || event.shiftKey) return;
        if (root.dataset.tabbar === 'min' && phone.matches) return;
        if (location.search || location.hash) return;
        // aria-current can lag a moment behind an enhanced navigation that just changed the URL.
        if (new URL(tab.href, location.href).pathname !== location.pathname) return;
        event.preventDefault();
        event.stopPropagation();
        const still = matchMedia('(prefers-reduced-motion: reduce)').matches;
        window.scrollTo({ top: 0, behavior: still ? 'instant' : 'smooth' });
    }, true);

    // Settings open from any page, by the round button or another link, and lead on to sub-pages and
    // saves, so the page they were opened from is kept for the tab, not in the address. Coming back
    // into them (a back button, the browser's back) keeps it: else a page opened from the settings
    // would become the way out of them, and the two back buttons would lead in a circle.
    const openedFrom = 'dao-settings-from';
    const isSettings = path => /^\/profile(\/|$)/.test(path);
    const doors = /^\/(sign-in|invite|guest|offline)(\/|$)/; // nobody wants to go back to these
    // Help, its news and its roadmap lead back to the settings, so they are no way out of them either.
    const isHelp = path => /^\/(help|news|roadmap)(\/|$)/.test(path);
    const openedBySettings = url => isSettings(url.searchParams.get('from') ?? '');
    let shown = null; // the page on screen; null until the first one of this load is in
    let returning = false;
    const comesFrom = () => {
        if (shown) return shown;
        const load = performance.getEntriesByType('navigation')[0]?.type;
        if (load === 'reload' || load === 'back_forward') return new URL(location.href);
        const before = document.referrer ? new URL(document.referrer) : null;
        return before?.origin === location.origin ? before : null;
    };
    const keepWayOut = () => {
        const from = comesFrom();
        const back = returning;
        shown = new URL(location.href);
        returning = false;
        if (!isSettings(location.pathname) || back) return;
        if (from && (isSettings(from.pathname) || isHelp(from.pathname) || openedBySettings(from))) return;
        try {
            if (from && !doors.test(from.pathname)) sessionStorage.setItem(openedFrom, from.pathname + from.search);
            else sessionStorage.removeItem(openedFrom);
        } catch { /* no storage: back leads to the recipes */ }
    };
    // Capture: before the navigation starts. The address may have changed since the page came in
    // (a tour drops its query); on a second tap it can already be that of the settings.
    document.addEventListener('click', event => {
        returning = event.target instanceof Element && !!event.target.closest('.back-link');
        if (!isSettings(location.pathname)) shown = new URL(location.href);
    }, true);
    window.addEventListener('popstate', () => { returning = true; }, true);
    const pointBack = () => {
        keepWayOut();
        const link = document.querySelector('[data-settings-back]');
        if (!link) return;
        try {
            const from = sessionStorage.getItem(openedFrom) ?? '/';
            link.setAttribute('href', from);
            // Help offers the tours of that page first.
            document.querySelector('.settings a[href^="/help"]')?.setAttribute('href', `/help?from=${encodeURIComponent(from.split('?')[0])}`);
        } catch { /* keeps "/" */ }
    };

    window.addEventListener('scroll', onScroll, { passive: true });
    phone.addEventListener('change', () => setMin(false));
    const reset = () => { setMin(false); lastY = window.scrollY; onScroll(); watchTitle(); pointBack(); };
    document.addEventListener('DOMContentLoaded', reset);
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', reset));
    if (document.readyState !== 'loading') reset();
})();
