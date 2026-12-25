// An invitation as a code on the screen (InviteCode.razor). A one-time link asks the server every
// few seconds whether it still works ([data-invite-watch]): once somebody came in the code gives way
// to a check mark, once it has ended or expired it leaves, so no dead code stays on the screen. Only
// while the page is visible and in use: each question keeps the server awake (ADR 0003).
(() => {
    if (!window.Blazor) return;
    const everyMs = 2000;
    const idleMs = 10 * 60 * 1000;
    const shownMs = 2500; // how long the check mark stands before the page shows the new state
    let timer;
    let asking = false;
    let lastUse = Date.now();
    let goneSince = 0;

    const waiting = () => document.querySelector('[data-invite-watch]:not([data-invite-in], [data-removed])');

    // The secret leaves the page with the code, not only the sight of it.
    const forget = code => { const field = code.querySelector('input'); field.value = field.defaultValue = ''; };

    const cameIn = code => {
        code.setAttribute('data-invite-in', '');
        const joined = code.querySelector('[data-invite-joined]');
        joined.textContent = joined.dataset.inviteJoined;
        const tile = code.querySelector('[role="img"]');
        tile.removeAttribute('role');
        tile.removeAttribute('aria-label');
        forget(code);
        setTimeout(() => { if (code.isConnected) window.dao.refresh(); }, shownMs);
    };

    // It closes like a removed row (css/swipe-remove.css), so what stands below glides up.
    const leave = async code => {
        forget(code);
        code.style.setProperty('--row-height', `${code.offsetHeight}px`);
        code.setAttribute('data-removed', 'now');
        await Promise.allSettled(code.getAnimations().map(motion => motion.finished));
    };

    const ask = async () => {
        clearTimeout(timer);
        const code = waiting();
        if (!code || asking || document.visibilityState !== 'visible' || Date.now() - lastUse > idleMs) return;
        asking = true;
        let state = null;
        try {
            const answer = await fetch(code.dataset.inviteWatch, { cache: 'no-store', credentials: 'same-origin' });
            if (answer.ok) state = await answer.text();
        } catch { /* offline: ask again */ }
        asking = false;
        if (code !== waiting()) { ask(); return; }
        // The invitation is taken a moment before the account is saved: "gone" counts once it lasts.
        goneSince = state === 'gone' ? goneSince || Date.now() : 0;
        if (state === 'in') cameIn(code);
        else if (goneSince && Date.now() - goneSince >= everyMs) leave(code).then(() => { if (code.isConnected) { code.remove(); window.dao.refresh(); } });
        else timer = setTimeout(ask, everyMs);
    };

    // "Beenden" next to the code: it leaves at the tap, the page that follows no longer has it.
    document.addEventListener('submit', e => {
        const code = waiting();
        const id = e.target.matches('form[action="/account/end-invite"]') && new FormData(e.target).get('id');
        if (code && id && code.dataset.inviteWatch.endsWith(`/${id}`)) leave(code);
    });

    const start = () => { goneSince = 0; ask(); };
    const used = () => { lastUse = Date.now(); ask(); };
    Blazor.addEventListener('enhancedload', start);
    ['visibilitychange', 'pointerdown', 'keydown'].forEach(type => document.addEventListener(type, used, { passive: true }));
    window.addEventListener('pageshow', used);
    start();

    // The app's own scan button read a link: one of our invitations opens here, everything else is
    // the caller's. A full load: the invitation pages have a layout and a sign-in of their own.
    window.dao.openInvitation = text => {
        let url;
        try { url = new URL(text.trim()); } catch { return false; }
        if (url.origin !== location.origin || !/^\/(invite|guest|host)\/[\w-]+$/.test(url.pathname)) return false;
        location.assign(url.pathname);
        return true;
    };
})();
