// "⋯" menus (MoreSheet, css/more-menu.css): placed next to the button that opened them, below it
// when there is room and above it otherwise, aligned to its right edge, and growing out of it.
(() => {
    const gap = 8;
    let invoker = null;
    let open = null; // the open menu: { menu, button, top } with the button's place when it opened
    document.addEventListener('click', e => { invoker = e.target.closest?.('[popovertarget]') ?? invoker; }, true);

    const place = (menu, button) => {
        const b = button.getBoundingClientRect();
        open = { menu, button, top: b.top };
        const below = window.innerHeight - b.bottom >= b.top;
        // At its button's right edge, but whole on screen when the button sits at the left. The menu
        // has no size before it opens: its width is the one of css/more-menu.css.
        const rem = parseFloat(getComputedStyle(document.documentElement).fontSize);
        const width = Math.min(16 * rem, window.innerWidth - 32);
        // Beside the navigation rail (desktop) it opens to the right instead of over the rail.
        const start = document.querySelector('.main')?.getBoundingClientRect().left ?? 0;
        const edge = start > 0 && b.right - width < start ? b.left + width : b.right;
        const right = Math.max(gap, Math.min(window.innerWidth - edge, window.innerWidth - width - gap));
        menu.style.setProperty('--menu-right', `${right}px`);
        menu.style.setProperty('--menu-top', below ? `${b.bottom + gap}px` : 'auto');
        menu.style.setProperty('--menu-bottom', below ? 'auto' : `${window.innerHeight - b.top + gap}px`);
        // Never taller than the room on its side (a phone held sideways): its rows scroll inside.
        menu.style.setProperty('--menu-room', `${(below ? window.innerHeight - b.bottom : b.top) - 2 * gap}px`);
        // Grows from the middle of the button: its distance from the menu's right edge.
        const fromRight = window.innerWidth - right - (b.left + b.width / 2);
        menu.style.setProperty('--menu-ox', `calc(100% - ${fromRight}px)`);
        menu.style.setProperty('--menu-oy', below ? '0%' : '100%');
    };

    document.addEventListener('beforetoggle', e => {
        const menu = e.target;
        if (!(menu instanceof HTMLElement) || !menu.matches('[data-more-menu]')) return;
        if (e.newState !== 'open') {
            if (open?.menu === menu) open = null;
            return;
        }
        const button = e.source
            ?? (invoker?.getAttribute('popovertarget') === menu.id ? invoker : null)
            ?? document.querySelector(`[popovertarget="${CSS.escape(menu.id)}"]`);
        if (!button) return;
        place(menu, button);
    }, true);

    // The menu is fixed, its button is not: once the page takes the button away, the menu closes.
    // A few pixels are the rest of a flick that the tap stopped.
    const follow = () => {
        if (open && Math.abs(open.button.getBoundingClientRect().top - open.top) > 2 * gap) open.menu.hidePopover();
    };
    document.addEventListener('scroll', follow, { capture: true, passive: true });
    window.addEventListener('resize', () => open?.menu.hidePopover());

    // A page that refreshes itself keeps an open menu (js/app.js, catchingUp), but the patch drops
    // the place set here and may move or replace the button.
    window.addEventListener('load', () => window.Blazor?.addEventListener?.('enhancedload', () => {
        if (!open) return;
        const { menu } = open;
        const button = document.querySelector(`[popovertarget="${CSS.escape(menu.id)}"]`);
        const b = button?.getBoundingClientRect();
        if (b?.width > 0 && b.bottom > 0 && b.top < window.innerHeight) { place(menu, button); return; }
        open = null;
        if (menu.isConnected) menu.hidePopover();
    }));
})();
