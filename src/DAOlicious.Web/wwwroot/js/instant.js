// Instant actions (ADR 0089, docs/plans/instant.md 53b): a tap on a form marked data-instant
// shows its new state at once and saves in the background, instead of waiting for the post,
// the redirect and the re-render. The new state is declared in the markup, never computed:
//  - data-instant="pressed": the button flips aria-pressed, a hidden field marked
//    data-instant-flip flips between "true" and "false" (the next tap sends the opposite);
//  - data-instant="choice": the pressed button becomes the chosen one of its row;
//  - data-instant="value": buttons with data-instant-step (stars) light up to the chosen one,
//    data-instant-on names the class of a lit button; the chosen one again sends 0 (clears);
//    a [data-instant-words] element shows its data-words-<n> text.
// The server answers 204 to such posts (InstantResults), 422 when it stored nothing. A form marked data-instant-refresh
// re-renders in place once the answer is there, for what only the server can show (the
// follow-up questions after "not tolerated"), but only once no instant post of the page is on
// its way, so the re-render never shows a state from before a later tap. A failure (no 2xx,
// or a redirect: nothing was stored) brings back the state before the oldest unconfirmed tap,
// shakes the control once and says "Nicht gespeichert". After 10 s without an answer the post
// may still have been stored, so the page re-renders from the server instead; when that
// re-render does not land either, the failure shows as above.
// A re-render patches forms in place, so it can show a state from before a tap made while it
// was on its way: the forms with unconfirmed taps get their tapped state back once it lands,
// and a snapshot is only put back on the render it was taken from.
// Offline, or without fetch, the form stays a normal post (js/app.js says it is offline).
(() => {
    if (!window.fetch || !window.AbortController) return;

    const timeoutMs = 10000;
    const latest = new WeakMap(); // form → sequence number of its newest post
    const queue = new WeakMap(); // form → its post still on the way
    const unconfirmed = new WeakMap(); // form → [{ seq, saved, shown }] of its taps not answered yet
    let inFlight = 0; // instant posts of the page still on their way
    let refreshWanted = false;
    let renders = 0; // re-renders of the page, so a snapshot is never put back over a newer one
    const pending = new Set(); // forms with unconfirmed taps
    const checks = new Set(); // timers of timed-out posts waiting for their re-render

    // js/app.js holds live refreshes back while a tap is not confirmed.
    const count = by => {
        inFlight += by;
        if (window.dao) window.dao.saving = inFlight;
    };

    const refresh = () => {
        refreshWanted = true;
        if (inFlight === 0) {
            refreshWanted = false;
            window.dao?.refresh?.();
        }
    };

    // keepalive: a tap right before leaving the page is still saved.
    const send = (form, body) => {
        const abort = new AbortController();
        const timer = setTimeout(() => abort.abort(), timeoutMs);
        return fetch(form.action, {
            method: 'POST',
            body,
            credentials: 'same-origin',
            headers: { 'X-DAO-Instant': '1' },
            keepalive: true,
            signal: abort.signal,
        })
            .then(r => {
                if (!r.ok || r.redirected) throw new Error(String(r.status));
                window.dao?.adoptStamp?.(r.headers.get('X-DAO-Stamp-Before'), r.headers.get('X-DAO-Stamp'));
            })
            .finally(() => clearTimeout(timer));
    };

    const text = key => document.getElementById('dao-texts')?.dataset[key] ?? '';

    // Everything a state change touches, so a failure can put it back exactly.
    const snapshot = form => [...form.querySelectorAll('button, input[type="hidden"], [data-instant-words]')].map(el => ({
        el,
        pressed: el.getAttribute('aria-pressed'),
        value: 'value' in el ? el.value : null,
        className: el.className,
        words: el.hasAttribute('data-instant-words') ? el.textContent : null,
    }));
    const restore = saved => saved.forEach(({ el, pressed, value, className, words }) => {
        if (pressed === null) el.removeAttribute('aria-pressed'); else el.setAttribute('aria-pressed', pressed);
        if (value !== null) el.value = value;
        el.className = className;
        if (words !== null) el.textContent = words;
    });

    const apply = (form, button) => {
        const buttons = [...form.querySelectorAll('button[type="submit"], button:not([type])')];
        switch (form.dataset.instant) {
            case 'pressed':
                button.setAttribute('aria-pressed', button.getAttribute('aria-pressed') === 'true' ? 'false' : 'true');
                form.querySelectorAll('input[data-instant-flip]').forEach(input => { input.value = input.value === 'true' ? 'false' : 'true'; });
                break;
            case 'choice':
                buttons.filter(b => b.name === button.name).forEach(b => b.setAttribute('aria-pressed', b === button ? 'true' : 'false'));
                break;
            case 'value': {
                const chosen = Number(button.value);
                const on = form.dataset.instantOn;
                buttons.filter(b => b.dataset.instantStep).forEach(b => {
                    const step = Number(b.dataset.instantStep);
                    b.setAttribute('aria-pressed', step === chosen ? 'true' : 'false');
                    if (on) b.classList.toggle(on, step <= chosen);
                    b.value = String(step === chosen ? 0 : step);
                });
                const words = form.querySelector('[data-instant-words]');
                if (words) words.textContent = words.getAttribute('data-words-' + chosen) ?? words.textContent;
                break;
            }
            default:
                return false;
        }
        // Marks the control that just changed, so its motion (the heart filling) plays at the
        // tap and not each time a page with a saved state opens.
        form.querySelectorAll('[data-instant-just]').forEach(el => el.removeAttribute('data-instant-just'));
        button.setAttribute('data-instant-just', '');
        return true;
    };

    window.Blazor?.addEventListener?.('enhancedload', () => {
        renders++;
        checks.forEach(clearTimeout);
        checks.clear();
        pending.forEach(form => {
            const open = unconfirmed.get(form);
            if (!form.isConnected || !open?.length) { pending.delete(form); return; }
            const shown = open[open.length - 1].shown;
            restore(shown.items);
            shown.render = renders;
            open.forEach(p => { p.saved.render = renders; });
        });
    });

    const fail = (form, button, saved) => {
        // A re-render replaced the form, or patched it since the snapshot: only the server can
        // show the state now.
        if (form.isConnected && saved.render === renders) restore(saved.items); else refresh();
        button.removeAttribute('data-instant-just');
        const shaken = button.isConnected ? button : form;
        shaken.classList.remove('instant-shake');
        void shaken.offsetWidth; // restart the animation on a second failure
        shaken.classList.add('instant-shake');
        shaken.addEventListener('animationend', () => shaken.classList.remove('instant-shake'), { once: true });
        window.dao?.showError?.(text('textNotSaved'), '', null);
    };

    // Window, capture phase: before js/app.js marks the form busy and before Blazor posts it.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.matches('[data-instant]') || !navigator.onLine) return;
        const button = e.submitter;
        if (!(button instanceof HTMLButtonElement)) return;
        const body = new FormData(form);
        if (button.name) body.append(button.name, button.value); // before the state changes its value
        const saved = { items: snapshot(form), render: renders };
        if (!apply(form, button)) return;
        const shown = { items: snapshot(form), render: renders };
        e.preventDefault();
        e.stopImmediatePropagation();

        const seq = (latest.get(form) ?? 0) + 1;
        latest.set(form, seq);
        if (!unconfirmed.has(form)) unconfirmed.set(form, []);
        unconfirmed.get(form).push({ seq, saved, shown });
        pending.add(form);
        count(1);
        // One post at a time per form, so the server stores the taps in the order they were made.
        const sent = (queue.get(form) ?? Promise.resolve()).then(() => send(form, body)).then(
            () => {
                // Stored: every older tap of this form is superseded by this one.
                const open = unconfirmed.get(form) ?? [];
                open.splice(0, open.filter(p => p.seq <= seq).length);
                if (open.length === 0) pending.delete(form);
                if (latest.get(form) !== seq) return; // a newer tap is on its way and wins
                if (form.hasAttribute('data-instant-refresh')) refreshWanted = true;
            },
            error => {
                if (latest.get(form) !== seq) return; // the newest tap decides what is shown
                const oldest = unconfirmed.get(form)?.[0]?.saved ?? saved;
                unconfirmed.delete(form);
                pending.delete(form);
                if (error?.name !== 'AbortError') { fail(form, button, oldest); return; }
                // No answer in time: the post may still have been stored, so ask the server, and
                // say it was not saved when the server does not answer that either.
                const check = setTimeout(() => { checks.delete(check); fail(form, button, oldest); }, timeoutMs);
                checks.add(check);
                refresh();
            })
            .finally(() => {
                count(-1);
                if (refreshWanted) refresh();
            });
        queue.set(form, sent);
    }, true);
})();
