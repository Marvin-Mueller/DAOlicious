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
        setTimeout(() => leave([code]), shownMs); // its row stays: who came in takes that place
    };

    // What comes back in the place of the code ([data-after-code]) opens once the page follows.
    const afterCode = () => document.querySelector('[data-after-code]');
    let opens = false;
    const open = el => {
        if (!el?.offsetHeight) return;
        el.style.setProperty('--row-height', `${el.offsetHeight}px`);
        el.setAttribute('data-restored', '');
        el.addEventListener('animationend', () => el.removeAttribute('data-restored'), { once: true });
    };

    // It closes like a removed row (css/swipe-remove.css), so what stands below glides up.
    const close = async el => {
        el.style.setProperty('--row-height', `${el.offsetHeight}px`);
        el.setAttribute('data-removed', 'now');
        await Promise.allSettled(el.getAnimations().map(motion => motion.finished));
    };
    const rowOf = id => document.querySelector(`form[data-ends-link="${CSS.escape(id)}"]`)?.closest('li');
    const leave = async ([code, row]) => {
        forget(code);
        await Promise.all([code, row].filter(Boolean).map(close));
        if (!code.isConnected) return;
        code.remove();
        opens = !afterCode();
        window.dao.refresh();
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
        else if (goneSince && Date.now() - goneSince >= everyMs) leave([code, rowOf(code.dataset.linkId)]);
        else timer = setTimeout(ask, everyMs);
    };

    // Ending a link (form[data-ends-link]): its row and its code close first, then the form is sent,
    // because the answer replaces the page and would cut the motion off. The code keeps its link until
    // then: when the server cannot be reached, both come back.
    const closing = new Map(); // form -> what it closed; a second tap meanwhile is not sent twice
    const sending = new WeakSet();
    // An older link next to the fresh code of another one: that code cannot be shown again, so the page
    // stays as it is. Anything but the usual answer goes the normal way, which also says what went wrong.
    const endedQuietly = async form => {
        try {
            const answer = await fetch(form.action, { method: 'POST', body: new FormData(form), credentials: 'same-origin' });
            return answer.ok && new URL(answer.url).pathname === location.pathname;
        } catch { return false; }
    };
    window.addEventListener('submit', async e => {
        const form = e.target;
        const id = form.dataset.endsLink;
        if (!id || !navigator.onLine || sending.delete(form)) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        if (closing.has(form)) return;
        const code = document.querySelector('[data-link-id]:not([data-invite-in], [data-removed])');
        const another = code && code.dataset.linkId !== id;
        const parts = [form.closest('li'), another ? null : code].filter(Boolean);
        closing.set(form, parts);
        await Promise.all(parts.map(close));
        // Without a motion to wait for, this still runs inside the submit event, where the browser
        // ignores a second submit of the same form.
        await new Promise(done => setTimeout(done));
        if (!form.isConnected) return;
        if (another && await endedQuietly(form)) {
            closing.delete(form);
            parts.forEach(el => el.remove());
            return;
        }
        opens = !afterCode();
        sending.add(form);
        form.requestSubmit(e.submitter);
    }, true);
    window.addEventListener('dao:failed', () => {
        [...closing.values()].flat().forEach(el => el.removeAttribute('data-removed'));
        closing.clear();
        opens = false;
        ask();
    });
    const start = () => {
        goneSince = 0;
        closing.clear();
        if (opens) open(afterCode());
        opens = false;
        ask();
    };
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
        // Their layout does not fade in, and a browser that finds that out late reports an error.
        window.addEventListener('pageswap', e => e.viewTransition?.skipTransition(), { once: true });
        location.assign(url.pathname);
        return true;
    };
})();
