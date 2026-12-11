// How-to hints shown once (declutter, Components/UI/OnceHint.razor): when a page shows one,
// its key goes into the dao-seen cookie, and the server leaves the hint out from then on.
// Runs on load and after every enhanced navigation.
(() => {
    const cookie = 'dao-seen';
    const note = () => {
        const shown = [...document.querySelectorAll('[data-once]')].map(el => el.dataset.once);
        if (shown.length === 0) return;
        const current = document.cookie.split('; ').find(c => c.startsWith(cookie + '='))?.slice(cookie.length + 1) ?? '';
        const seen = new Set(decodeURIComponent(current).split('.').filter(Boolean));
        const before = seen.size;
        shown.forEach(key => seen.add(key));
        if (seen.size === before) return;
        document.cookie = `${cookie}=${encodeURIComponent([...seen].join('.'))}; path=/; max-age=31536000; samesite=lax`;
    };
    note();
    window.Blazor?.addEventListener('enhancedload', note);
})();
