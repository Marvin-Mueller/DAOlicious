// Kitchen card full screen (wish 14b, ADR 0033): "Show full screen" puts the card over the
// whole screen (Fullscreen API where there is one, a fixed layer everywhere, e.g. iPhone)
// and keeps the screen awake while it shows. Close button, Escape or leaving full screen
// end it. Hidden without script; the card itself works without. Delegated, so it survives
// Blazor's enhanced navigation.
(() => {
    let lock = null;
    let opener = null;

    const card = () => document.getElementById('kitchen-card');
    const reveal = () => document.querySelectorAll('[data-card-full][hidden]').forEach(el => el.hidden = false);

    const keepAwake = async () => {
        if (!('wakeLock' in navigator) || document.visibilityState !== 'visible') return;
        try { lock = await navigator.wakeLock.request('screen'); } catch { lock = null; }
    };
    const letSleep = () => { lock?.release().catch(() => {}); lock = null; };

    const open = async button => {
        const el = card();
        if (!el || el.classList.contains('allergy-card--full')) return;
        opener = button;
        el.classList.add('allergy-card--full');
        el.setAttribute('role', 'dialog');
        el.setAttribute('aria-modal', 'true');
        const close = el.querySelector('[data-card-close]');
        if (close) { close.hidden = false; close.focus(); }
        if (typeof el.requestFullscreen === 'function') el.requestFullscreen().catch(() => { /* fixed layer is enough */ });
        await keepAwake();
    };

    const close = () => {
        const el = card();
        if (!el || !el.classList.contains('allergy-card--full')) return;
        el.classList.remove('allergy-card--full');
        el.removeAttribute('role');
        el.removeAttribute('aria-modal');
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
        if (document.visibilityState === 'visible' && card()?.classList.contains('allergy-card--full')) keepAwake();
    });
    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', () => { letSleep(); reveal(); });
    reveal();
})();
