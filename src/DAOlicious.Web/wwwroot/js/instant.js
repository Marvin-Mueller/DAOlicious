// Instant actions (ADR 0089, docs/plans/instant.md 53b): a tap on a form marked data-instant
// shows its new state at once and saves in the background, instead of waiting for the post,
// the redirect and the re-render. The new state is declared in the markup, never computed:
//  - data-instant="pressed": the button flips aria-pressed, a hidden field marked
//    data-instant-flip flips between "true" and "false" (the next tap sends the opposite);
//  - data-instant="choice": the pressed button becomes the chosen one of its row;
//  - data-instant="value": buttons with data-instant-step (stars) light up to the chosen one,
//    data-instant-on names the class of a lit button; the chosen one again sends 0 (clears);
//    a [data-instant-words] element shows its data-words-<n> text.
// The server answers 204 to such posts (InstantResults). A form marked data-instant-refresh
// re-renders in place once the answer is there, for what only the server can show (the
// follow-up questions after "not tolerated"). A failure (no 2xx, or no answer after 10 s)
// brings the old state back, shakes the control once and says "Nicht gespeichert".
// Offline, or without fetch, the form stays a normal post (js/app.js says it is offline).
(() => {
    if (!window.fetch || !window.AbortController) return;

    const timeoutMs = 10000;
    const latest = new WeakMap(); // form → sequence number of its newest post
    const queue = new WeakMap(); // form → its post still on the way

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
            .then(r => { if (!r.ok) throw new Error(String(r.status)); })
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

    const fail = (form, button, saved) => {
        restore(saved);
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
        const saved = snapshot(form);
        if (!apply(form, button)) return;
        e.preventDefault();
        e.stopImmediatePropagation();

        const seq = (latest.get(form) ?? 0) + 1;
        latest.set(form, seq);
        // One post at a time per form, so the server stores the taps in the order they were made.
        const sent = (queue.get(form) ?? Promise.resolve()).then(() => send(form, body)).then(
            () => {
                if (latest.get(form) !== seq) return; // a newer tap is on its way and wins
                if (form.hasAttribute('data-instant-refresh')) window.dao?.refresh?.();
            },
            () => { if (latest.get(form) === seq) fail(form, button, saved); });
        queue.set(form, sent);
    }, true);
})();
