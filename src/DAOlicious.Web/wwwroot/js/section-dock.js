// Jump bar of the recipe page (wish 49e, css/section-dock.css). Without script its links are
// plain anchors. With it, a tap scrolls smoothly (instantly with reduced motion), moves the
// focus to the section for keyboard and screen reader users, and leaves no history entry
// per jump; while scrolling, the place you are in carries aria-current="location".
// Delegated and re-read on every scroll, so it survives Blazor's enhanced navigation.
(() => {
    const dock = () => document.querySelector('[data-section-dock]');
    const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');

    const sections = bar => [...bar.querySelectorAll('a[href^="#"]')]
        .map(link => ({ link, target: document.getElementById(decodeURIComponent(link.hash.slice(1))) }))
        .filter(s => s.target);

    // The last section whose top has passed the upper third of the screen; at the very
    // bottom of the page the last one, even if it is too short to get there.
    const mark = () => {
        const bar = dock();
        if (!bar) return;
        const all = sections(bar);
        const line = window.innerHeight / 3;
        let current = null;
        for (const s of all) {
            if (s.target.getBoundingClientRect().top <= line) current = s;
        }
        const bottom = window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 2;
        if (bottom && all.length) current = all[all.length - 1];
        for (const s of all) {
            if (s === current) s.link.setAttribute('aria-current', 'location');
            else s.link.removeAttribute('aria-current');
        }
    };

    let queued = false;
    const schedule = () => {
        if (queued) return;
        queued = true;
        requestAnimationFrame(() => { queued = false; mark(); });
    };

    // Capture phase: runs before Blazor's own link handling, which would add a history entry.
    document.addEventListener('click', e => {
        const link = e.target.closest?.('[data-section-dock] a[href^="#"]');
        if (!link || e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        const target = document.getElementById(decodeURIComponent(link.hash.slice(1)));
        if (!target) return;
        e.preventDefault();
        e.stopPropagation();
        target.scrollIntoView({ behavior: reduced.matches ? 'auto' : 'smooth', block: 'start' });
        if (!target.hasAttribute('tabindex')) target.setAttribute('tabindex', '-1');
        target.focus({ preventScroll: true });
    }, true);

    window.addEventListener('scroll', schedule, { passive: true });
    window.addEventListener('resize', schedule, { passive: true });
    document.addEventListener('DOMContentLoaded', schedule);
    window.Blazor?.addEventListener('enhancedload', schedule);
    document.addEventListener('dao-swapped', schedule); // a new dock swapped in (js/version-swap.js)
    schedule();
})();
