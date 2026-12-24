// The check mark of a chip draws itself right as the chip is switched on (css/motion.css). A chip
// around a checkbox or radio is marked here, a toggle button by js/instant.js. Not :focus in CSS:
// moving the focus onto a chosen chip would replay the motion, and Safari does not focus a tapped box.
(() => {
    document.addEventListener('change', e => {
        const chip = e.target instanceof HTMLInputElement ? e.target.closest('label.chip') : null;
        chip?.toggleAttribute('data-instant-just', e.target.checked);
    });
    // Off again once drawn or cut short, so a chip that is hidden and shown again stays still.
    // A cancel from a chip switched off and on again arrives late, while the new motion already runs: keep that one.
    const settle = e => {
        if (e.animationName !== 'check-draw') return;
        const restarted = e.type === 'animationcancel' && e.target.getAnimations().some(a => a.animationName === 'check-draw');
        if (!restarted) e.target.closest('[data-instant-just]')?.removeAttribute('data-instant-just');
    };
    document.addEventListener('animationend', settle);
    document.addEventListener('animationcancel', settle);
})();
