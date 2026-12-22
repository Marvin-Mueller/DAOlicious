// The knob of a segmented control glides to the chosen item (prototype, plan redesign R7):
// the edge in the direction of travel goes first, the other follows, like the tab pill.
// Without this script the chosen item keeps its own background (app.css), so nothing depends
// on it. One knob per .segmented, under its items. A radio or toggle moves the knob at once; a
// segment of links is patched by the next page, which drops the knob: the page transition
// carries it over (js/page-motion.js), and without one it stands at the new choice.
(() => {
    const on = '.segmented__item:is([aria-current="page"], [aria-pressed="true"], :has(input:checked))';
    const reduced = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
    const sides = ['left', 'right', 'top', 'bottom'];
    const last = new Map(); // "path#index" -> where that knob last stood

    const all = () => [...document.querySelectorAll('.segmented')];
    const keyOf = seg => `${location.pathname}#${all().indexOf(seg)}`;

    // A segment in a closed sheet has no size yet: it is placed once it gets one.
    const sized = new ResizeObserver(entries => entries.forEach(({ target }) =>
        glide(target, target.querySelector(`:scope > ${on}`), null)));

    const knobOf = seg => {
        let knob = seg.querySelector(':scope > .segmented__knob');
        if (!knob) {
            sized.observe(seg);
            knob = document.createElement('span');
            knob.className = 'segmented__knob';
            knob.setAttribute('aria-hidden', 'true');
            seg.prepend(knob);
            seg.setAttribute('data-knob', '');
        }
        return knob;
    };

    const spotOf = (seg, item) => ({
        left: item.offsetLeft,
        right: seg.clientWidth - item.offsetLeft - item.offsetWidth,
        top: item.offsetTop,
        bottom: seg.clientHeight - item.offsetTop - item.offsetHeight,
    });

    const put = (seg, knob, spot) => {
        sides.forEach(side => { knob.style[side] = `${spot[side]}px`; });
        last.set(keyOf(seg), spot);
    };

    const glide = (seg, item, from) => {
        const knob = knobOf(seg);
        knob.hidden = !item;
        if (!item) return;
        const to = spotOf(seg, item);
        knob.style.transition = 'none';
        if (!from || reduced() || sides.every(side => from[side] === to[side])) {
            put(seg, knob, to);
            return;
        }
        put(seg, knob, from);
        void knob.offsetWidth;
        const lead = 'calc(var(--dur-liquid) * 0.6) var(--ease-liquid)';
        const trail = 'var(--dur-liquid) var(--ease-liquid) 40ms';
        const [first, then] = to.left > from.left ? ['right', 'left'] : ['left', 'right'];
        knob.style.transition = `${first} ${lead}, ${then} ${trail}, top ${lead}, bottom ${lead}`;
        put(seg, knob, to);
    };

    const placeAll = (from = true) => all().forEach(seg => glide(seg, seg.querySelector(`:scope > ${on}`), from ? last.get(keyOf(seg)) ?? null : null));
    // The page transition places the new page's knobs itself, where they stand at once, and lets
    // the knob it moves glide as a whole (js/page-motion.js).
    const expose = () => { window.dao = window.dao ?? {}; window.dao.placeKnobs = () => placeAll(false); };
    expose();

    document.addEventListener('click', e => {
        const item = e.target.closest?.('.segmented > .segmented__item');
        if (!item) return;
        const seg = item.parentElement;
        const from = last.get(keyOf(seg)) ?? null;
        // After the click: a radio or toggle has changed in place. A link's page moves the knob
        // with its transition (js/page-motion.js).
        requestAnimationFrame(() => {
            if (item.matches(on)) glide(seg, item, from);
        });
    });

    window.addEventListener('load', () => {
        expose(); // js/app.js sets window.dao afresh
        window.Blazor?.addEventListener('enhancedload', () => placeAll());
    });
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', placeAll); else placeAll();
})();
