// The knob of a segmented control glides to the chosen item, and the pill of the tab bar to the
// new tab (prototype, docs/features/redesign.md): the edge in the direction of travel goes first, the
// other follows. Both glide in the live page, under the labels, also while a view transition
// cross-fades the page around them (js/page-motion.js): a picture of the knob would stretch and
// cover the words. Without this script the chosen item keeps its own background (css/base/04-controls.css), so
// nothing depends on it. One knob per .segmented; a segment of links is patched by the next
// page, which drops the knob: it starts again where the tapped one stood.
(() => {
    const on = '.segmented__item:is([aria-current="page"], [aria-pressed="true"], :has(input:checked))';
    const reduced = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
    const sides = ['left', 'right', 'top', 'bottom'];
    const last = new Map(); // "path#index" -> where that knob last stood
    const sizes = new WeakMap(); // segmented control -> its size when the knob was placed
    const waiting = new WeakMap(); // tapped control in a sheet that is still closed -> where its knob starts
    let tapped = null; // the link tapped last: { at, index, from } of a segment, { at, pill } of a tab

    const all = () => [...document.querySelectorAll('.segmented')];
    const keyOf = seg => `${location.pathname}#${all().indexOf(seg)}`;
    const sizeOf = seg => `${seg.clientWidth}x${seg.clientHeight}`;
    const recent = () => (tapped && Date.now() - tapped.at < 1000 ? tapped : null);

    // A segment in a closed sheet has no size yet: it is placed once it gets one. A size that
    // has not changed since is no news, and placing the knob again would cut its glide short.
    const sized = new ResizeObserver(entries => entries.forEach(({ target }) => {
        if (sizes.get(target) === sizeOf(target)) return;
        place(target, waiting.get(target) ?? null);
        if (target.clientWidth > 0) waiting.delete(target);
    }));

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

    // Moves an absolutely placed element from one set of insets to another. No edge overshoots:
    // the knob would leave its track, or shrink below its size when the trailing edge does.
    const glide = (el, from, to) => {
        const trailing = [to.left > from.left ? 'left' : 'right', to.top > from.top ? 'top' : 'bottom'];
        const pace = side => (trailing.includes(side) ? 'var(--dur-liquid) var(--ease-soft)' : 'var(--dur-slow) var(--ease-enter)');
        el.style.transition = 'none';
        sides.forEach(side => { el.style[side] = `${from[side]}px`; });
        void el.offsetWidth;
        el.style.transition = sides.map(side => `${side} ${pace(side)}`).join(', ');
        sides.forEach(side => { el.style[side] = `${to[side]}px`; });
    };

    const place = (seg, from) => {
        const item = seg.querySelector(`:scope > ${on}`);
        const knob = knobOf(seg);
        knob.hidden = !item;
        if (!item || seg.clientWidth === 0) return;
        const to = spotOf(seg, item);
        if (from && !reduced() && sides.some(side => from[side] !== to[side])) {
            glide(knob, from, to);
        } else {
            knob.style.transition = 'none';
            sides.forEach(side => { knob.style[side] = `${to[side]}px`; });
        }
        last.set(keyOf(seg), to);
        sizes.set(seg, sizeOf(seg));
    };

    // Where the knob of this control starts from: the tapped one of the page before, else its own
    // last place on this page.
    const startOf = seg => {
        const tap = recent();
        return (tap?.from && tap.index === all().indexOf(seg) ? tap.from : last.get(keyOf(seg))) ?? null;
    };

    // The pill sits in the active tab: its start is the old tab's place, seen from the new one.
    const movePill = () => {
        const from = recent()?.pill;
        const pill = document.querySelector('.tabbar .nav-item__pill');
        if (!from || !pill || reduced()) return;
        const to = pill.getBoundingClientRect();
        if (from.width === 0 || to.width === 0) return;
        glide(pill,
            { left: from.left - to.left, right: to.right - from.right, top: from.top - to.top, bottom: to.bottom - from.bottom },
            { left: 0, right: 0, top: 0, bottom: 0 });
    };

    document.addEventListener('click', e => {
        if (!(e.target instanceof Element)) return;
        if (e.target.closest('.tabbar a[href]')) {
            tapped = { at: Date.now(), pill: document.querySelector('.tabbar .nav-item__pill')?.getBoundingClientRect() };
            return;
        }
        const item = e.target.closest('.segmented > .segmented__item');
        const seg = item?.parentElement;
        tapped = seg ? { at: Date.now(), index: all().indexOf(seg), from: last.get(keyOf(seg)) ?? null } : null;
        if (!item || item.matches('a[href]')) return;
        // After the click: a radio or toggle has changed in place.
        requestAnimationFrame(() => { if (item.matches(on)) place(seg, last.get(keyOf(seg)) ?? null); });
    }, true);

    // Scripts put radios back without a click while their sheet is closed (js/filter-sheet.js on
    // cancel): an opening sheet shows the choice as it is now.
    document.addEventListener('toggle', e => {
        if (e.newState !== 'open' || !(e.target instanceof Element)) return;
        e.target.querySelectorAll('.segmented').forEach(seg => place(seg, null));
    }, true);

    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', () => {
        all().forEach((seg, index) => {
            const from = startOf(seg);
            if (seg.clientWidth === 0 && recent()?.index === index) waiting.set(seg, from);
            place(seg, from);
        });
        movePill();
        tapped = null;
    }));
    const start = () => all().forEach(seg => place(seg, null));
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start); else start();
})();
