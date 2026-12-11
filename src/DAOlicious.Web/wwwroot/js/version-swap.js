// "Original · Angepasst" on the device (Marvin, 2026-12-11). The recipe page sends the other text
// along in a <template data-version-alt> (RecipeDetail.razor): the same parts (ingredients with
// the switch, steps, share text, the jump bar's way into cooking mode, the shopping form's
// version), each marked data-version-part. A tap on the switch's link to that text swaps the
// parts in place: no request, so it is instant and works offline; the scroll position stays and
// the address follows, so reload, print, share and cooking mode show the same text. The parts
// that went out wait in the template for the way back. Without script, or for a text the page
// did not send (the original next to our version), the link loads the page as before.
(() => {
    const template = () => document.querySelector('template[data-version-alt]');
    const address = href => { const url = new URL(href, location.href); return url.pathname + url.search; };

    const swap = alt => {
        const outgoing = document.createDocumentFragment();
        for (const part of [...alt.content.querySelectorAll('[data-version-part]')]) {
            const live = document.querySelector(`[data-version-part="${CSS.escape(part.dataset.versionPart)}"]`);
            if (!live) continue;
            live.replaceWith(part);
            outgoing.append(live);
        }
        const to = address(alt.dataset.href);
        alt.dataset.href = location.pathname + location.search;
        alt.content.replaceChildren(outgoing);
        history.replaceState(history.state, '', to);
        document.dispatchEvent(new CustomEvent('dao-swapped'));
        document.querySelector('.adapt__switch [aria-current]')?.focus({ preventScroll: true });
    };

    // On window in the capture phase: before Blazor's enhanced navigation and js/app.js see the tap.
    window.addEventListener('click', e => {
        const link = e.target instanceof Element ? e.target.closest('.adapt__switch a[href]') : null;
        const alt = template();
        if (!link || !alt || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        if (address(link.href) !== address(alt.dataset.href)) return;
        e.preventDefault();
        e.stopPropagation();
        swap(alt);
    }, true);
})();
