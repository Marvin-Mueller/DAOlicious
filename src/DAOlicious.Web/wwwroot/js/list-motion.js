// A list shows what a form just changed in it: a new row grows into place, the others glide aside,
// and after a removal they close the gap. data-moves="<name>" marks the list, data-row-key="<key>"
// every row (or group of rows) in it. Blazor patches rows by position, so an element can become its
// neighbour's: rows are told apart by their key, never by their element.
// Only after a post the person made here, also when the list is on the page the post leads to
// ("Person hinzufügen"): never on load, on a link, or when someone else changed the list. The page is
// already in its final state and takes every tap; the motion is only drawn on top.
(() => {
    if (!window.Blazor || !Element.prototype.animate) return;
    const known = new Map(); // list name -> its rows: key -> { top: place inside the row around it, … }
    const running = new Map(); // element -> its animation
    let postedOn = ''; // the page the form was on
    let listsAtPost = []; // names of the lists that page showed

    const token = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    const ms = name => { const value = token(name); return parseFloat(value) * (value.endsWith('ms') ? 1 : 1000) || 0; };

    const spotsOf = list => {
        const spots = new Map();
        const tops = new Map([[list, list.getBoundingClientRect().top]]);
        for (const row of list.querySelectorAll('[data-row-key]')) {
            const top = row.getBoundingClientRect().top;
            tops.set(row, top);
            const around = row.parentElement.closest('[data-row-key], [data-moves]');
            const key = `${around === list ? '' : around.dataset.rowKey}/${row.dataset.rowKey}`;
            let name = key;
            for (let n = 2; spots.has(name); n++) name = `${key}#${n}`;
            spots.set(name, { row, around: around === list ? null : key.slice(0, key.indexOf('/')), top: top - tops.get(around) });
        }
        return spots;
    };
    const remember = () => document.querySelectorAll('[data-moves]').forEach(list =>
        known.set(list.dataset.moves, spotsOf(list)));

    const play = (row, frames, options) => {
        const animation = row.animate(frames, options);
        running.set(row, animation);
        animation.finished.catch(() => { }).finally(() => { if (running.get(row) === animation) running.delete(row); });
    };

    const show = list => {
        const samePage = postedOn === location.pathname;
        // An empty page has no list yet: its first row is new too.
        const was = known.get(list.dataset.moves) ?? (samePage ? new Map() : null);
        const spots = spotsOf(list);
        known.set(list.dataset.moves, spots);
        if (!was) return;
        const still = matchMedia('(prefers-reduced-motion: reduce)').matches;
        const duration = still ? ms('--dur-fade') : ms('--dur-slow');
        // On another page the new page slides in first (js/page-motion.js).
        const delay = samePage ? 0 : ms('--dur-page');
        const fresh = new Set();
        for (const [name, { row, around, top }] of spots) {
            const before = was.get(name);
            if (!before) {
                fresh.add(name.slice(name.indexOf('/') + 1));
                if (around !== null && fresh.has(around)) continue; // its whole group is new and grows as one
                play(row, still ? { opacity: [0, 1] } : { opacity: [0, 1], scale: [0.9, 1] },
                    { duration, delay, easing: token('--ease-enter'), fill: 'backwards' });
            } else if (!still && Math.abs(before.top - top) >= 1) {
                play(row, { translate: [`0 ${before.top - top}px`, '0 0'] },
                    { duration, delay, easing: token('--ease-soft'), fill: 'backwards' });
            }
        }
    };

    const post = window.daoAfterPost(() => {
        remember(); // rows may have moved since the page came (a fold, an instant tap)
        postedOn = location.pathname;
        listsAtPost = [...document.querySelectorAll('[data-moves]')].map(list => list.dataset.moves);
    });

    window.Blazor.addEventListener('enhancedload', () => {
        running.forEach(animation => animation.cancel()); // the patch may have given the element to another row
        running.clear();
        const lists = [...document.querySelectorAll('[data-moves]')];
        if (!post.answering()) { remember(); return; }
        // The person's change emptied the page: a row that comes back later is new again.
        if (postedOn === location.pathname) {
            listsAtPost.filter(name => !lists.some(list => list.dataset.moves === name)).forEach(name => known.delete(name));
        }
        if (lists.length === 0) return;
        lists.forEach(show);
        post.forget();
    });
    remember();
})();
