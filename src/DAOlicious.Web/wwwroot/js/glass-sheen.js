// Soft light under the finger on floating glass (ADR 0085, css/glass.css). While a finger or
// pointer is on a glass control, its position goes into --gx/--gy, where the control's
// --glass-spot-layer draws a soft spot. Pure decoration: without script the spot stays
// outside the control. Delegated on the document, so it survives enhanced navigation.
//
// Without a finger the light follows the tilt of the phone (prototype), one lamp over the whole
// screen. iOS sends the tilt only after a yes to its motion question, which js/eggs.js asks on
// the week plan; nothing is asked for a mere shimmer.
(() => {
    const glass = '.tabbar, .scan-btn, .section-dock, .glass-btn, .back-link, .sheet, .more-menu';
    let lit = null;

    const light = event => {
        const el = event.target instanceof Element ? event.target.closest(glass) : null;
        if (lit && lit !== el) clear();
        if (!el) return;
        const box = el.getBoundingClientRect();
        el.style.setProperty('--gx', `${event.clientX - box.left}px`);
        el.style.setProperty('--gy', `${event.clientY - box.top}px`);
        lit = el;
    };

    const clear = () => {
        if (!lit) return;
        lit.style.removeProperty('--gx');
        lit.style.removeProperty('--gy');
        lit = null;
    };

    const floating = '.tabbar, .scan-btn, .section-dock, .glass-btn, .back-link';
    const still = matchMedia('(prefers-reduced-motion: reduce)');
    const clamp = v => Math.max(-1, Math.min(1, v));
    let lamp = null;
    let frame = 0;
    const shine = () => {
        frame = 0;
        const all = [...document.querySelectorAll(floating)].filter(el => el !== lit);
        const boxes = all.map(el => el.getBoundingClientRect()); // read all, then write all
        all.forEach((el, i) => {
            el.style.setProperty('--gx', `${lamp.x - boxes[i].left}px`);
            el.style.setProperty('--gy', `${lamp.y - boxes[i].top}px`);
        });
    };
    window.addEventListener('deviceorientation', event => {
        if (event.gamma === null || event.beta === null || still.matches || document.hidden) return;
        // The angles belong to the device; turned on its side, the screen's axes swap.
        const { beta, gamma } = event;
        const [side, front] = { 90: [beta, -gamma], 270: [-beta, gamma] }[screen.orientation?.angle] ?? [gamma, beta];
        // 45 degrees is how a phone is held; 30 more to any side reach the edge of the screen.
        const x = innerWidth * (0.5 + clamp(side / 30) * 0.6);
        const y = innerHeight * (0.5 + clamp((front - 45) / 30) * 0.5);
        // A phone in the hand always trembles: only a move one can see repaints the glass.
        if (lamp && Math.hypot(x - lamp.x, y - lamp.y) < 6) return;
        lamp = { x, y };
        frame ||= requestAnimationFrame(shine);
    });

    document.addEventListener('pointerdown', light, { passive: true });
    document.addEventListener('pointermove', event => {
        if (event.pointerType === 'mouse' || event.buttons) light(event);
    }, { passive: true });
    for (const type of ['pointerup', 'pointercancel']) {
        document.addEventListener(type, event => { if (event.pointerType !== 'mouse') clear(); }, { passive: true });
    }
    document.addEventListener('pointerleave', clear, { passive: true });
})();
