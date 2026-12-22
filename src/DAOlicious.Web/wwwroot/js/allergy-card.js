// Kitchen card full screen (ADR 0033): "Show full screen" puts the card over the
// whole screen (Fullscreen API where there is one, a fixed layer everywhere, e.g. iPhone)
// and keeps the screen awake while it shows. Close button, Escape or leaving full screen
// end it. Hidden without script; the card itself works without. Delegated, so it survives
// Blazor's enhanced navigation.
(() => {
    let lock = null;
    let opener = null;

    const card = () => document.getElementById('kitchen-card');
    const reveal = () => document.querySelectorAll('[data-card-full][hidden]').forEach(el => el.hidden = false);

    const isFull = () => card()?.classList.contains('allergy-card--full') === true;

    const keepAwake = async () => {
        if (!('wakeLock' in navigator) || document.visibilityState !== 'visible') return;
        try {
            const granted = await navigator.wakeLock.request('screen');
            // Closed while the request was pending: let the screen sleep again.
            if (isFull()) { lock = granted; } else { granted.release().catch(() => {}); }
        } catch { lock = null; }
    };

    // While the card fills the screen, everything else is inert (also for screen readers
    // in the fixed-layer mode without the Fullscreen API).
    let inerted = [];
    const setInert = el => {
        for (let node = el; node && node !== document.body; node = node.parentElement) {
            for (const sibling of node.parentElement?.children ?? []) {
                if (sibling !== node && !sibling.inert) { sibling.inert = true; inerted.push(sibling); }
            }
        }
    };
    const clearInert = () => { inerted.forEach(el => { el.inert = false; }); inerted = []; };
    // The folded questions open for the waiter and for paper, and fold again afterwards.
    const unfold = () => card()?.querySelectorAll('details:not([open])').forEach(d => { d.open = true; d.dataset.unfolded = ''; });
    const refold = () => card()?.querySelectorAll('details[data-unfolded]').forEach(d => { d.open = false; delete d.dataset.unfolded; });

    const letSleep = () => { lock?.release().catch(() => {}); lock = null; };

    const open = async button => {
        const el = card();
        if (!el || el.classList.contains('allergy-card--full')) return;
        opener = button;
        el.classList.add('allergy-card--full');
        unfold();
        el.setAttribute('data-live-busy', ''); // a live refresh would close it in the waiter's hand
        el.setAttribute('role', 'dialog');
        el.setAttribute('aria-modal', 'true');
        setInert(el);
        const close = el.querySelector('[data-card-close]');
        if (close) { close.hidden = false; close.focus(); }
        if (typeof el.requestFullscreen === 'function') el.requestFullscreen().catch(() => { /* fixed layer is enough */ });
        await keepAwake();
    };

    const close = () => {
        const el = card();
        if (!el || !el.classList.contains('allergy-card--full')) return;
        el.classList.remove('allergy-card--full');
        refold();
        el.removeAttribute('data-live-busy');
        el.removeAttribute('role');
        el.removeAttribute('aria-modal');
        clearInert();
        const button = el.querySelector('[data-card-close]');
        if (button) button.hidden = true;
        letSleep();
        const back = opener;
        opener = null;
        // Leaving full screen moves focus to the page; give it back to the button afterwards.
        if (document.fullscreenElement) document.exitFullscreen().catch(() => {}).finally(() => back?.focus());
        else back?.focus();
    };

    document.addEventListener('click', e => {
        const full = e.target.closest?.('[data-card-full]');
        const shut = e.target.closest?.('[data-card-close]');
        if (full) open(full);
        else if (shut) close();
    });
    document.addEventListener('keydown', e => { if (e.key === 'Escape') close(); });
    document.addEventListener('fullscreenchange', () => { if (!document.fullscreenElement) close(); });
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'visible' && isFull()) keepAwake();
    });
    window.addEventListener('beforeprint', unfold);
    window.addEventListener('afterprint', () => { if (!isFull()) refold(); });
    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', () => { letSleep(); clearInert(); reveal(); });
    reveal();
})();
