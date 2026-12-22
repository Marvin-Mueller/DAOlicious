// Soft light under the finger on floating glass (ADR 0085, css/glass.css). While a finger or
// pointer is on a glass control, its position goes into --gx/--gy, where the control's
// --glass-spot-layer draws a soft spot. Pure decoration: without script the spot stays
// outside the control. Delegated on the document, so it survives enhanced navigation.
(() => {
    const glass = '.tabbar, .section-dock, .glass-btn, .back-link, .sheet, .more-menu';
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

    document.addEventListener('pointerdown', light, { passive: true });
    document.addEventListener('pointermove', event => {
        if (event.pointerType === 'mouse' || event.buttons) light(event);
    }, { passive: true });
    for (const type of ['pointerup', 'pointercancel']) {
        document.addEventListener(type, event => { if (event.pointerType !== 'mouse') clear(); }, { passive: true });
    }
    document.addEventListener('pointerleave', clear, { passive: true });
})();
