// Text size "Automatic" (docs/design/README.md, "Text size"): the pages follow the text size set
// in iOS, which Safari and home-screen apps tell a page only through the system font
// -apple-system-body. It is measured here and mapped to the app's own sizes instead of being used
// as the root size: every page is built and checked for those, iOS goes up to three times as large.
// The cookie lets the server render the next page in the right size from its first paint on, and
// tells the settings that this device can offer "Automatic".
(() => {
    // macOS knows the font too, but its 13 px say nothing about a chosen size.
    if (!window.CSS?.supports?.('font', '-apple-system-body') || !matchMedia('(pointer: coarse)').matches) return;

    // Body text in px: 17 is the iOS default, 19 to 23 the larger standard sizes, 28 and up the
    // accessibility sizes. Smaller ones stay at Normal, the app has none below it.
    const steps = [
        { from: 28, key: 'sehr-gross', attribute: 'larger' },
        { from: 19, key: 'gross', attribute: 'large' },
        { from: 0, key: 'normal', attribute: null },
    ];
    const root = document.documentElement;

    const measure = () => {
        const probe = document.createElement('span');
        probe.hidden = true;
        probe.style.font = '-apple-system-body';
        root.append(probe);
        const px = parseFloat(getComputedStyle(probe).fontSize);
        probe.remove();
        return px;
    };

    const follow = () => {
        const px = measure();
        const step = steps.find(s => px >= s.from);
        if (!step) return;
        const secure = location.protocol === 'https:' ? '; Secure' : '';
        document.cookie = `dao-text-device=${step.key}; Path=/; Max-Age=34560000; SameSite=Lax${secure}`;
        // Only without a choice of their own (App.razor).
        if (!root.hasAttribute('data-text-auto')) return;
        if (step.attribute) root.setAttribute('data-text', step.attribute); else root.removeAttribute('data-text');
    };

    follow();
    // An enhanced navigation can bring the attributes of a page made for another size (stored, offline).
    window.Blazor?.addEventListener('enhancedload', follow);
    // Back from the iOS settings, or from the page cache.
    document.addEventListener('visibilitychange', () => { if (!document.hidden) follow(); });
    window.addEventListener('pageshow', e => { if (e.persisted) follow(); });
})();
