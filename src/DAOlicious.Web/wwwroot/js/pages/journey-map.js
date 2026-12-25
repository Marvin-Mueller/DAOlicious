// A country cooked since the map was last open on this device pops up in its colour, so the map shows
// what the last dish added. Known countries, and all of them on the first visit, simply stand there.
(() => {
    const key = 'dao-journey-seen';
    const arrive = () => {
        const shapes = [...document.querySelectorAll('.journey-map [data-cooked]')];
        if (!document.querySelector('.journey-map')) return;
        const codes = [...new Set(shapes.map(el => el.dataset.cooked))];
        let seen;
        try {
            seen = JSON.parse(localStorage.getItem(key) ?? 'null');
            localStorage.setItem(key, JSON.stringify(codes));
        } catch { return; }
        if (!Array.isArray(seen)) return;
        shapes.filter(el => !seen.includes(el.dataset.cooked)).forEach(el => {
            el.setAttribute('data-arrived', '');
            el.addEventListener('animationend', () => el.removeAttribute('data-arrived'), { once: true });
        });
    };
    window.Blazor?.addEventListener('enhancedload', arrive);
    arrive();
})();
