// "⋯" menus (MoreSheet, css/more-menu.css): placed next to the button that opened them, below it
// when there is room and above it otherwise, aligned to its right edge, and growing out of it.
(() => {
    let invoker = null;
    document.addEventListener('click', e => { invoker = e.target.closest?.('[popovertarget]') ?? invoker; }, true);

    document.addEventListener('beforetoggle', e => {
        const menu = e.target;
        if (!(menu instanceof HTMLElement) || !menu.matches('[data-more-menu]') || e.newState !== 'open') return;
        const button = e.source
            ?? (invoker?.getAttribute('popovertarget') === menu.id ? invoker : null)
            ?? document.querySelector(`[popovertarget="${CSS.escape(menu.id)}"]`);
        if (!button) return;
        const b = button.getBoundingClientRect();
        const gap = 8;
        const below = window.innerHeight - b.bottom >= b.top;
        // At its button's right edge, but whole on screen when the button sits at the left. The menu
        // has no size before it opens: its width is the one of css/more-menu.css.
        const rem = parseFloat(getComputedStyle(document.documentElement).fontSize);
        const width = Math.min(16 * rem, window.innerWidth - 32);
        const right = Math.max(gap, Math.min(window.innerWidth - b.right, window.innerWidth - width - gap));
        menu.style.setProperty('--menu-right', `${right}px`);
        menu.style.setProperty('--menu-top', below ? `${b.bottom + gap}px` : 'auto');
        menu.style.setProperty('--menu-bottom', below ? 'auto' : `${window.innerHeight - b.top + gap}px`);
        // Grows from the middle of the button: its distance from the menu's right edge.
        const fromRight = window.innerWidth - right - (b.left + b.width / 2);
        menu.style.setProperty('--menu-ox', `calc(100% - ${fromRight}px)`);
        menu.style.setProperty('--menu-oy', below ? '0%' : '100%');
    }, true);
})();
