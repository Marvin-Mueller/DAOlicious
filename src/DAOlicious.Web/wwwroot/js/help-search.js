// Search on the help page (docs/features/redesign.md): typing filters every tour, article and answer
// ([data-help] rows and <details>) by its text; groups with a match open, sections with nothing
// left hide, and a line says when nothing matches. Pure presentation over the rendered page; without script the
// field stays hidden. Survives enhanced navigation (delegated input, reveal on every load).
(() => {
    const items = root => root.querySelectorAll('.list > li, .faq__item, .faq details');
    const norm = s => s.toLocaleLowerCase().normalize('NFD').replace(/\p{M}/gu, '');

    // What a row is found by: its text and words it no longer shows (data-help-words).
    const words = item => norm(`${item.textContent} ${item.querySelector('[data-help-words]')?.dataset.helpWords ?? ''}`);

    // Naming a group lists all of it ("Rundgang" lists every tour). Only for a word of its heading
    // typed almost to the end, or for its first words ("Häufige Fragen"): "Hint" or "Grund" must
    // not bring everything under "Hintergründe".
    const namesGroup = (item, q) => {
        const heading = norm(item.closest('.fold')?.querySelector(':scope > summary')?.textContent ?? '').trim();
        return q.length >= 4 && (q.includes(' ')
            ? heading.startsWith(q)
            : heading.split(/[^\p{L}\p{N}]+/u).some(word => word.startsWith(q) && word.length - q.length <= 2));
    };

    const filter = input => {
        const root = input.closest('[data-help]');
        if (!root) return;
        const q = norm(input.value.trim());
        let any = false;
        for (const item of items(root)) {
            const hit = !q || words(item).includes(q) || namesGroup(item, q);
            item.hidden = !hit;
            any ||= hit;
        }
        // A group heading goes with its list when nothing in it matches.
        for (const heading of root.querySelectorAll('h3')) {
            const list = heading.nextElementSibling;
            if (!list?.matches('.list')) continue;
            const empty = !!q && [...list.children].every(i => i.hidden);
            heading.hidden = empty;
            list.hidden = empty;
        }
        for (const section of root.querySelectorAll('section')) {
            const list = [...items(section)];
            section.hidden = !!q && list.length > 0 && list.every(i => i.hidden);
        }
        // Groups with a match open while searching; the ones the search opened close again after.
        for (const fold of root.querySelectorAll('.fold')) {
            const hit = !!q && [...items(fold)].some(i => !i.hidden);
            if (hit && !fold.open) {
                fold.dataset.searched = ''; // first: js/hash-fold.js must not keep it as opened by the person
                fold.open = true;
            } else if (!hit && 'searched' in fold.dataset) {
                fold.open = false;
                delete fold.dataset.searched;
            }
        }
        const none = root.querySelector('[data-help-none]');
        if (none) none.hidden = !q || any;
    };

    const reveal = () => {
        for (const box of document.querySelectorAll('[data-help-search][hidden]')) box.hidden = false;
    };

    document.addEventListener('input', e => {
        if (e.target instanceof HTMLInputElement && e.target.closest('[data-help-search]')) filter(e.target);
    });
    document.addEventListener('DOMContentLoaded', reveal);
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', reveal));
    if (document.readyState !== 'loading') reveal();
})();
