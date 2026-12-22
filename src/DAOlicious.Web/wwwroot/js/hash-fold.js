// Folded sections (<details>) that should not snap shut:
// - a link or redirect to "#id" inside a fold opens it (e.g. "Wie war's?" after answering);
// - a fold marked data-keep-open="<name>" stays as the person left it on that page for the
//   browser session: enhanced form posts patch the page with the server's closed state, so the
//   open ones are opened again in the same task, before anything is painted (no flicker).
(() => {
    'use strict';

    const key = name => `dao-fold:${location.pathname}:${name}`;

    // jumped: the person just followed a link here. The browser may have opened the fold itself by
    // then, so an open fold still needs the scroll; after any other patch it must stay where it is.
    const openTarget = jumped => {
        if (!location.hash) return;
        const target = document.getElementById(decodeURIComponent(location.hash.slice(1)));
        const fold = target?.querySelector(':scope > details') ?? target?.closest('details');
        if (!(fold instanceof HTMLDetailsElement) || (fold.open && !jumped)) return;
        // Opened at once: while the fold still grows (css/motion.css) the browser does not reliably
        // scroll to anything inside it.
        fold.dataset.jump = '';
        fold.open = true;
        target.scrollIntoView({ block: 'start' });
        requestAnimationFrame(() => delete fold.dataset.jump);
    };

    const restore = (jumped = false) => {
        for (const fold of document.querySelectorAll('details[data-keep-open]')) {
            if (sessionStorage.getItem(key(fold.dataset.keepOpen)) === '1') fold.open = true;
        }
        openTarget(jumped);
    };

    // "toggle" does not bubble; capture it on the document for every fold.
    document.addEventListener('toggle', e => {
        const fold = e.target;
        if (!(fold instanceof HTMLDetailsElement) || !fold.dataset.keepOpen) return;
        if (fold.open) sessionStorage.setItem(key(fold.dataset.keepOpen), '1');
        else sessionStorage.removeItem(key(fold.dataset.keepOpen));
    }, true);

    // Enhanced navigation swaps the page without a load event; Blazor exists only after load
    // (in the native app without page events).
    window.addEventListener('load', () => window.Blazor?.addEventListener?.('enhancedload', () => restore()));
    window.addEventListener('hashchange', () => restore(true));
    // Blazor handles a link to a place on the same page itself, without a hashchange.
    document.addEventListener('click', e => {
        const link = e.target instanceof Element ? e.target.closest('a[href*="#"]') : null;
        if (link && link.pathname === location.pathname && link.search === location.search) requestAnimationFrame(() => openTarget(true));
    });
    document.addEventListener('DOMContentLoaded', () => restore());
    restore();
})();
