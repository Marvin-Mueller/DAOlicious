// Folded sections (<details>) that should not snap shut:
// - a link or redirect to "#id" inside a fold opens it (e.g. "Wie war's?" after answering);
// - a fold marked data-keep-open="<name>" stays as the person left it on that page for the
//   browser session: enhanced form posts patch the page with the server's closed state, so the
//   open ones are opened again in the same task, before anything is painted (no flicker).
(() => {
    'use strict';

    const key = name => `dao-fold:${location.pathname}:${name}`;

    const openTarget = () => {
        if (!location.hash) return;
        const target = document.getElementById(decodeURIComponent(location.hash.slice(1)));
        const fold = target?.querySelector(':scope > details') ?? target?.closest('details');
        if (!(fold instanceof HTMLDetailsElement) || fold.open) return;
        fold.open = true;
        // One frame later: the fold opens with a transition (css/motion.css), and until its first
        // frame the browser does not scroll to anything inside it.
        requestAnimationFrame(() => target.scrollIntoView({ block: 'start' }));
    };

    const restore = () => {
        for (const fold of document.querySelectorAll('details[data-keep-open]')) {
            if (sessionStorage.getItem(key(fold.dataset.keepOpen)) === '1') fold.open = true;
        }
        openTarget();
    };

    // "toggle" does not bubble; capture it on the document for every fold.
    document.addEventListener('toggle', e => {
        const fold = e.target;
        if (!(fold instanceof HTMLDetailsElement) || !fold.dataset.keepOpen) return;
        if (fold.open) sessionStorage.setItem(key(fold.dataset.keepOpen), '1');
        else sessionStorage.removeItem(key(fold.dataset.keepOpen));
    }, true);

    // Enhanced navigation swaps the page without a load event; Blazor exists only after load.
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', restore));
    window.addEventListener('hashchange', restore);
    // Blazor handles a link to a place on the same page itself, without a hashchange.
    document.addEventListener('click', e => {
        const link = e.target instanceof Element ? e.target.closest('a[href*="#"]') : null;
        if (link && link.pathname === location.pathname && link.search === location.search) requestAnimationFrame(openTarget);
    });
    document.addEventListener('DOMContentLoaded', restore);
    restore();
})();
