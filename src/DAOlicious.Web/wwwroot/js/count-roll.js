// A number that a tap changed rolls to its new value (css/motion.css): the old one leaves, the new
// one follows from below when it grew, from above when it fell. data-count-roll="<what it counts>"
// marks an element whose first text holds the number; the first number that differs rolls.
// The text itself is never touched, so a screen reader and a page patch only ever see the new
// value: a highlight hides the number while ::before and ::after draw both.
// Only after a post the person made here, at the tap (js/instant.js) or with the page that
// answers it: never on load, on a link, or when someone else changed the list.
(() => {
    if (!window.Blazor || !window.CSS?.highlights || !window.Highlight) return;
    const answerMs = 10000; // as long as js/instant.js waits for an answer
    const still = matchMedia('(prefers-reduced-motion: reduce), (forced-colors: active)');
    const covered = new Highlight();
    CSS.highlights.set('count-roll', covered);
    const rolls = new Map(); // element → its running roll { from, to, start, range }
    let before = new Map(); // what each count said before the tap
    let tapped = -Infinity;

    const counts = () => [...document.querySelectorAll('[data-count-roll]')].filter(el => el.firstChild instanceof Text);
    const numbers = text => [...text.matchAll(/\d+(?:[.,]\d+)?/g)];
    const valueOf = number => Number(number.replace(',', '.'));

    const end = (el, roll) => {
        if (rolls.get(el) !== roll) return; // a newer roll took over
        rolls.delete(el);
        covered.delete(roll.range);
        el.removeAttribute('data-roll-from');
        el.removeAttribute('data-roll-to');
    };

    const play = (el, from, start = performance.now()) => {
        const text = el.firstChild;
        const old = numbers(from);
        const now = numbers(text.data);
        const at = now.findIndex((n, i) => n[0] !== old[i]?.[0]);
        if (still.matches || at < 0 || old.length !== now.length || el.getClientRects().length !== 1) return;
        const running = rolls.get(el);
        if (running) end(el, running);

        const range = new Range();
        range.setStart(text, now[at].index);
        range.setEnd(text, now[at].index + now[at][0].length);
        const number = range.getBoundingClientRect();
        const box = el.getBoundingClientRect();
        const roll = { from, to: text.data, start, range };
        rolls.set(el, roll);
        covered.add(range);
        el.style.setProperty('--roll-x', `${number.left - box.left}px`);
        el.style.setProperty('--roll-y', `${number.top - box.top}px`);
        el.style.setProperty('--roll-height', `${number.height}px`);
        el.style.setProperty('--roll-way', valueOf(now[at][0]) > valueOf(old[at][0]) ? '1' : '-1');
        el.style.setProperty('--roll-delay', `${start - performance.now()}ms`);
        el.dataset.rollFrom = old[at][0];
        el.dataset.rollTo = now[at][0];
        // Also when it is cut short, so a count that is hidden and shown again stays still. A page
        // patch cuts it too and goes on below, hence not before that had its turn.
        Promise.allSettled(el.getAnimations({ subtree: true }).map(a => a.finished)).then(() => setTimeout(() => end(el, roll)));
    };

    const rollChanged = () => {
        if (performance.now() - tapped > answerMs) return;
        for (const el of counts()) {
            const was = before.get(el.dataset.countRoll);
            const text = el.firstChild.data;
            if (was === undefined || was === text) continue;
            before.set(el.dataset.countRoll, text);
            play(el, was);
        }
    };

    // Window, capture phase, loaded before js/instant.js: the counts still say the old value here.
    window.addEventListener('submit', e => {
        if (!(e.target instanceof HTMLFormElement) || e.target.method !== 'post') return;
        before = new Map(counts().map(el => [el.dataset.countRoll, el.firstChild.data]));
        tapped = performance.now();
        requestAnimationFrame(rollChanged);
    }, true);
    const forget = () => { tapped = -Infinity; };
    document.addEventListener('click', e => { if (e.target instanceof Element && e.target.closest('a[href]')) forget(); }, true);
    window.addEventListener('popstate', forget);

    // After every other listener: js/instant.js puts back the state of taps still on their way.
    window.Blazor.addEventListener('enhancedload', () => queueMicrotask(() => {
        for (const [el, roll] of [...rolls]) {
            end(el, roll);
            if (el.isConnected && el.firstChild instanceof Text && el.firstChild.data === roll.to) play(el, roll.from, roll.start);
        }
        rollChanged();
    }));
})();
