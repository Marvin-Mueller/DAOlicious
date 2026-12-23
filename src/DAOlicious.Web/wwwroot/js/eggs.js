// Easter eggs (docs/design/README.md, "Character"; css/eggs.css): a basket rolls through when the last
// shopping line is ticked, a shake on the week plan rolls a dice for one free evening, and the
// logo at the bottom of help blooms on a tap. All decoration: they play on .egg-stage, which
// takes no taps, and never hold anything up.
(() => {
    const still = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
    const stage = () => document.getElementById('egg-stage');
    const play = (className, html) => {
        const el = document.createElement('div');
        el.className = className;
        el.innerHTML = html;
        stage()?.append(el);
        return el;
    };

    window.dao.bloom = logo => {
        logo.classList.remove('is-blooming');
        void logo.offsetWidth; // starts the animation again on a second tap
        logo.classList.add('is-blooming');
    };
    document.addEventListener('click', e => {
        const logo = e.target instanceof Element ? e.target.closest('[data-bloom]')?.querySelector('.logo-bloom') : null;
        if (logo) window.dao.bloom(logo);
    });

    // Shopping list done -------------------------------------------------------------------
    const basket = `<svg viewBox="0 0 70 56"><circle class="egg-basket__green" cx="22" cy="18" r="7"/>
        <circle class="egg-basket__yellow" cx="34" cy="14" r="8"/><circle class="egg-basket__red" cx="46" cy="19" r="6"/>
        <path class="egg-basket__body" d="M8 22h54l-6 22H14z"/><path d="m20 22 4 22M35 22v22M50 22l-4 22"/>
        <circle class="egg-basket__body" cx="20" cy="50" r="4"/><circle class="egg-basket__body" cx="50" cy="50" r="4"/></svg>`;
    const tickPath = '/shopping/tick';
    const openLines = () => document.querySelectorAll(`form[action="${tickPath}"] button[type=submit]:not([aria-pressed="true"])`).length;
    // On the window: js/offline.js keeps the tick from the document. It marks the line in the same
    // submit, so a moment later the page says whether anything is still open.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || form.getAttribute('action') !== tickPath || openLines() === 0) return;
        setTimeout(() => {
            if (openLines() > 0 || still() || document.querySelector('.egg-basket')) return;
            const el = play('egg-basket', basket);
            el.addEventListener('animationend', done => { if (done.target === el) el.remove(); });
        });
    }, true);

    // The dice on the week plan ----------------------------------------------------------------
    const pips = [[[50, 50]], [[28, 28], [72, 72]], [[28, 28], [50, 50], [72, 72]], [[28, 28], [72, 28], [28, 72], [72, 72]],
        [[28, 28], [72, 28], [50, 50], [28, 72], [72, 72]], [[28, 25], [72, 25], [28, 50], [72, 50], [28, 75], [72, 75]]];
    const sides = ['rotateY(0deg)', 'rotateY(90deg)', 'rotateX(90deg)', 'rotateX(-90deg)', 'rotateY(-90deg)', 'rotateY(180deg)'];
    const cube = `<div class="egg-dice__cube">${pips.map((dots, i) => `<div class="egg-dice__face" style="--side: ${sides[i]}">
        <svg viewBox="0 0 100 100">${dots.map(([x, y]) => `<circle cx="${x}" cy="${y}" r="9"/>`).join('')}</svg></div>`).join('')}</div>`;

    const diceForm = () => document.querySelector('form[data-dice]');
    let rolling = false;
    const roll = () => {
        const form = diceForm();
        if (!form || rolling || document.querySelector(':popover-open')) return;
        // On a stored copy from an earlier day the fill buttons are off (sw.js); the dice too.
        if (document.querySelector('.plan-fill button:disabled')) return;
        rolling = true;
        form.elements.roll.value = String(Math.floor(Math.random() * 1e6));
        const land = () => {
            rolling = false;
            // Moved on while it rolled: nothing gets planned behind the person's back.
            if (form.isConnected && location.pathname === '/week') form.requestSubmit();
        };
        if (still()) { land(); return; }
        const el = play('egg-dice', cube);
        navigator.vibrate?.(40);
        setTimeout(() => { el.remove(); land(); }, 1400);
    };

    // A shake is three hard jolts within a second: one alone is the phone being put down.
    const jolts = [];
    window.addEventListener('devicemotion', e => {
        if (location.pathname !== '/week') return;
        const a = e.accelerationIncludingGravity;
        if (!a || Math.abs(a.x) + Math.abs(a.y) + Math.abs(a.z) < 38) return;
        const now = Date.now();
        if (jolts.length > 0 && now - jolts.at(-1) < 80) return; // the same jolt
        while (jolts.length > 0 && now - jolts[0] > 1000) jolts.shift();
        jolts.push(now);
        if (jolts.length < 3) return;
        jolts.length = 0;
        roll();
    });

    // iOS gives motion only after asking, and only from a tap. The question comes with "Woche
    // füllen" or "Überrasch mich", where a random dish is what the person wants anyway; after a
    // no it never comes again.
    const refused = 'dao-motion-refused';
    let asked = false;
    document.addEventListener('click', e => {
        const ask = window.DeviceMotionEvent?.requestPermission;
        if (asked || !ask || !(e.target instanceof Element) || !e.target.closest('.plan-fill button')) return;
        try { if (localStorage.getItem(refused)) return; } catch { return; }
        asked = true;
        ask.call(window.DeviceMotionEvent).then(answer => {
            if (answer === 'denied') localStorage.setItem(refused, '1');
        }).catch(() => { /* not possible here: no dice */ });
    });
})();
