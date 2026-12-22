// Instant actions (ADR 0089, docs/plans/instant.md 53b): a tap on a form marked data-instant
// shows its new state at once and saves in the background, instead of waiting for the post,
// the redirect and the re-render. The new state is declared in the markup, never computed:
//  - data-instant="pressed": the button flips aria-pressed, a hidden field marked
//    data-instant-flip flips between "true" and "false" (the next tap sends the opposite);
//  - data-instant="choice": the pressed button becomes the chosen one of its row;
//  - data-instant="value": buttons with data-instant-step (stars) light up to the chosen one,
//    data-instant-on names the class of a lit button; the chosen one again sends 0 (clears);
//    a [data-instant-words] element shows its data-words-<n> text;
//  - data-instant="count": a stepper whose buttons carry the count they lead to; data-instant-step
//    is their distance (-1, 1), data-instant-max the upper limit (the lower one is 0), and
//    [data-instant-words] shows the new count;
//  - data-instant="done": a one-way mark: the button makes room for the hidden [data-instant-done].
// The server answers 204 to such posts (InstantResults), 422 when it stored nothing. A form marked data-instant-refresh
// re-renders in place once the answer is there, for what only the server can show (the
// follow-up questions after "not tolerated"), but only once no instant post of the page is on
// its way, so the re-render never shows a state from before a later tap. Its value names the
// query keys that only describe an earlier action (their toast would come back), and
// data-instant-fade the texts that fade in when that re-render changed them. A failure (no 2xx,
// or a redirect: nothing was stored) brings back the state before the oldest unconfirmed tap,
// shakes the control once and says "Nicht gespeichert".
// The server reads some counts from a cookie that only the answer sets (data-instant-first on
// the form): other forms and links tapped meanwhile wait for that answer, so the next page or
// the shopping list never works with an older count than the one shown.
// A re-render patches forms in place, so it can show a state from before a tap made while it
// was on its way: the forms with unconfirmed taps get their tapped state back once it lands,
// and a snapshot is only put back on the render it was taken from.
// Without a connection, or without an answer after 10 s, the tap keeps its state and waits in the
// outbox (js/outbox.js, 53c); every tap has an id, so one that was stored after all does not
// run twice. A page opened meanwhile (stored, or rendered before the tap arrived) shows the
// waiting taps too. data-instant-online: a form whose effect only the server can show (amounts)
// never waits; offline it stays a normal post (js/app.js says it is offline), and without an
// answer after 10 s the page re-renders from the server, because the post may still have been
// stored; when that does not land either, the failure shows as above. While the server restarts,
// the service worker repeats the post (sw.js), so every wait here is longer.
(() => {
    if (!window.fetch || !window.AbortController) return;
    const outbox = window.dao.outbox;

    const timeoutMs = 10000;
    const restartMs = 50000; // longer than the service worker keeps trying (sw.js, RESTART_WAIT_MS)
    const latest = new WeakMap(); // form → sequence number of its newest post
    const queue = new WeakMap(); // form → its post still on the way
    const unconfirmed = new WeakMap(); // form → [{ seq, saved, shown }] of its taps not answered yet
    let inFlight = 0; // instant posts of the page still on their way
    let refreshWanted = false;
    let dropKeys = []; // query keys the next re-render leaves out
    let fading = null; // element → its text before the re-render (data-instant-fade)
    const storedBefore = new WeakSet(); // forms with a stored tap the page was not re-rendered for
    let firstInFlight = 0; // posts of data-instant-first forms still on their way
    let firstFailed = false;
    let held = null; // the form or link that waits for them: { el, run }
    let renders = 0; // re-renders of the page, so a snapshot is never put back over a newer one
    const pending = new Set(); // forms with unconfirmed taps
    const deadlines = new Set(); // running timers: posts, and timed-out posts waiting for their re-render
    let unchecked = []; // timed-out posts whose re-render has not begun: what to do if it fails
    const checks = new Set(); // the same once it has begun: their deadlines

    // js/app.js holds live refreshes back while a tap is not confirmed.
    const count = by => {
        inFlight += by;
        if (window.dao) window.dao.saving = inFlight;
    };

    const refresh = () => {
        refreshWanted = true;
        if (inFlight === 0) {
            refreshWanted = false;
            window.dao?.refresh?.(dropKeys, () => {
                unchecked.forEach(giveUp => checks.add(deadline(giveUp)));
                unchecked = [];
            });
        }
    };
    const deadline = run => {
        const d = { run, timer: 0 };
        d.wait = ms => { clearTimeout(d.timer); d.timer = setTimeout(() => { d.stop(); run(); }, ms); };
        d.stop = () => { clearTimeout(d.timer); deadlines.delete(d); checks.delete(d); };
        deadlines.add(d);
        d.wait(timeoutMs);
        return d;
    };
    navigator.serviceWorker?.addEventListener('message', e => {
        if (e.data?.type === 'restarting') deadlines.forEach(d => d.wait(restartMs));
    });
    const refreshFor = form => {
        dropKeys = (form.dataset.instantRefresh ?? '').split(' ').filter(Boolean);
        const texts = form.dataset.instantFade;
        fading = texts ? new Map([...document.querySelectorAll(texts)].map(el => [el, el.textContent])) : null;
        refreshWanted = true;
    };
    const fadeChanged = () => {
        fading?.forEach((before, el) => {
            if (!el.isConnected || el.textContent === before) return;
            el.classList.add('instant-fade');
            el.addEventListener('animationend', () => el.classList.remove('instant-fade'), { once: true });
        });
        fading = null;
    };

    // The server answered, but stored nothing.
    class Refused extends Error {
        constructor(status) { super(String(status)); this.status = status; }
    }

    // keepalive: a tap right before leaving the page is still saved.
    const send = (path, body, id) => {
        const abort = new AbortController();
        const limit = deadline(() => abort.abort());
        return fetch(path, {
            method: 'POST',
            body,
            credentials: 'same-origin',
            headers: { 'X-DAO-Instant': '1', 'X-DAO-Action-Id': id },
            keepalive: true,
            signal: abort.signal,
        })
            .then(r => {
                if (!r.ok || r.redirected) throw new Refused(r.status);
                window.dao?.adoptStamp?.(r.headers.get('X-DAO-Stamp-Before'), r.headers.get('X-DAO-Stamp'));
            })
            .finally(limit.stop);
    };

    const text = key => document.getElementById('dao-texts')?.dataset[key] ?? '';

    // Everything a state change touches, so a failure can put it back exactly.
    const snapshot = form => [...form.querySelectorAll('button, input[type="hidden"], [data-instant-words], [data-instant-done]')].map(el => ({
        el,
        pressed: el.getAttribute('aria-pressed'),
        value: 'value' in el ? el.value : null,
        hidden: el.hidden,
        disabled: el.disabled === true,
        className: el.className,
        words: el.hasAttribute('data-instant-words') ? el.textContent : null,
    }));
    const restore = saved => saved.forEach(({ el, pressed, value, hidden, disabled, className, words }) => {
        if (pressed === null) el.removeAttribute('aria-pressed'); else el.setAttribute('aria-pressed', pressed);
        if (value !== null) el.value = value;
        if (hidden && !el.hidden && el === document.activeElement) saved.find(s => s.el.matches('button') && !s.hidden)?.el.focus({ preventScroll: true });
        el.hidden = hidden;
        if ('disabled' in el) el.disabled = disabled;
        el.className = className;
        if (words !== null) el.textContent = words;
    });

    const showWords = (form, chosen) => {
        const words = form.querySelector('[data-instant-words]');
        if (words) words.textContent = words.getAttribute('data-words-' + chosen) ?? words.textContent;
    };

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
                showWords(form, chosen);
                break;
            }
            case 'count': {
                const chosen = Number(button.value);
                const max = Number(form.dataset.instantMax);
                buttons.filter(b => b.dataset.instantStep).forEach(b => {
                    const next = chosen + Number(b.dataset.instantStep);
                    b.value = String(next);
                    b.disabled = next < 0 || next > max;
                });
                showWords(form, chosen);
                break;
            }
            case 'done':
                // Focus moves along, so a screen reader says the new state and the keyboard keeps its place.
                form.querySelectorAll('[data-instant-done]').forEach(el => { el.hidden = false; el.focus({ preventScroll: true }); });
                button.hidden = true;
                break;
            default:
                return false;
        }
        // Marks the control that just changed, so its motion (the heart filling) plays at the
        // tap and not each time a page with a saved state opens.
        form.querySelectorAll('[data-instant-just]').forEach(el => el.removeAttribute('data-instant-just'));
        button.setAttribute('data-instant-just', '');
        return true;
    };

    const pathOf = form => new URL(form.getAttribute('action'), location.href).pathname;
    // What a tap says, without what only belongs to the page it was made on.
    const fieldsOf = body => [...body].filter(([name]) => name !== '__RequestVerificationToken' && name !== 'returnUrl');
    const waitingTaps = () => outbox.list().filter(e => !e.batch);

    // Taps still in the outbox on a page that does not know them yet: a button that would send
    // exactly such a tap has not been shown as tapped. In the order of the taps, so of two on
    // one form the last one wins.
    const showWaiting = () => {
        for (const entry of waitingTaps()) {
            const wanted = JSON.stringify(entry.fields);
            for (const form of document.querySelectorAll('form[data-instant]')) {
                if (pathOf(form) !== entry.path) continue;
                const button = [...form.querySelectorAll('button')].find(b => {
                    const body = new FormData(form);
                    if (b.name) body.append(b.name, b.value);
                    return JSON.stringify(fieldsOf(body)) === wanted;
                });
                if (button && apply(form, button)) button.removeAttribute('data-instant-just');
            }
        }
    };

    window.addEventListener('dao:synced', e => {
        // The page shows the taps already; only what the server adds, or a refused tap shown as
        // stored, needs a re-render. The cooking mode never does: it would start from the top.
        const forms = [...document.querySelectorAll('form[data-instant]')].filter(form => e.detail.paths.includes(pathOf(form))
            && (form.hasAttribute('data-instant-refresh') || e.detail.refused.includes(pathOf(form))));
        if (forms.length === 0 || document.querySelector('[data-cook]')) return;
        e.preventDefault();
        dropKeys = forms.flatMap(form => (form.dataset.instantRefresh ?? '').split(' ').filter(Boolean));
        refresh();
    });

    window.Blazor?.addEventListener?.('enhancedload', () => {
        renders++;
        checks.forEach(d => d.stop());
        unchecked = [];
        pending.forEach(form => {
            const open = unconfirmed.get(form);
            if (!form.isConnected || !open?.length) { pending.delete(form); return; }
            const shown = open[open.length - 1].shown;
            restore(shown.items);
            shown.render = renders;
            open.forEach(p => { p.saved.render = renders; });
        });
        fadeChanged();
        showWaiting();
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
        window.dao?.showError?.(text('textNotSaved'), '', null, refreshWanted);
    };

    // Posts and links that need the stored count: only the last one tapped goes on.
    const release = () => { held?.el.removeAttribute('aria-busy'); held = null; };
    const hold = (e, el, run) => {
        e.preventDefault();
        e.stopImmediatePropagation();
        release();
        held = { el, run };
        el.setAttribute('aria-busy', 'true');
    };
    const goOn = () => {
        const next = held;
        const failed = firstFailed;
        firstFailed = false;
        release();
        // The count shown is not the stored one: a form would save the wrong amounts, so it stays
        // unsent and the message says "not saved". A link only reads and goes on.
        if (failed && next?.el instanceof HTMLButtonElement) window.dao?.showError?.(text('textNotSaved'), '', null, refreshWanted);
        else if (next?.el.isConnected) next.run();
    };
    window.addEventListener('click', e => {
        if (firstInFlight === 0 || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
        const a = e.target instanceof Element ? e.target.closest('a[href]') : null;
        if (!a || a.origin !== location.origin || a.target || a.hasAttribute('download')) return;
        if (a.pathname === location.pathname && a.search === location.search && a.hash) return;
        hold(e, a, () => a.click());
    }, true);

    // Window, capture phase: before js/app.js marks the form busy and before Blazor posts it.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        const button = e.submitter;
        if (!form.matches('[data-instant]')) {
            if (navigator.onLine && firstInFlight > 0) hold(e, button ?? form, () => form.requestSubmit(button));
            return;
        }
        const canWait = !form.hasAttribute('data-instant-online');
        if (!navigator.onLine && !canWait) return;
        if (!(button instanceof HTMLButtonElement)) return;
        // Url-encoded like a plain post: the service worker repeats only those through a restart.
        const body = new URLSearchParams(new FormData(form));
        if (button.name) body.append(button.name, button.value); // before the state changes its value
        const path = pathOf(form);
        const tap = { id: outbox.newId(), at: Date.now(), path, fields: fieldsOf(body) };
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
        const first = form.hasAttribute('data-instant-first');
        if (first) firstInFlight++;
        // One post at a time per form, so the server stores the taps in the order they were made.
        // Resolves to true when stored, false when the tap waits in the outbox; a tap made while
        // older ones wait there queues behind them.
        const wait = () => { if (!outbox.add(tap)) throw new Error('storage'); return false; };
        const deliver = async () => {
            if (canWait && (!navigator.onLine || waitingTaps().length > 0)) return wait();
            try {
                await send(path, body, tap.id);
                return true;
            } catch (error) {
                if (error instanceof Refused || !canWait) throw error;
                return wait(); // no connection, or no answer in time
            }
        };
        const sent = (queue.get(form) ?? Promise.resolve()).then(deliver).then(
            stored => {
                // Stored or kept on the device: every older tap of this form is superseded by this one.
                const open = unconfirmed.get(form) ?? [];
                open.splice(0, open.filter(p => p.seq <= seq).length);
                if (open.length === 0) pending.delete(form);
                if (latest.get(form) !== seq) { if (stored) storedBefore.add(form); return; } // a newer tap is on its way and wins
                storedBefore.delete(form); // a tap in the outbox re-renders the page once it is sent
                if (stored && form.hasAttribute('data-instant-refresh')) refreshFor(form);
            },
            error => {
                if (latest.get(form) !== seq) return; // the newest tap decides what is shown
                const oldest = unconfirmed.get(form)?.[0]?.saved ?? saved;
                unconfirmed.delete(form);
                pending.delete(form);
                if (first) firstFailed = true;
                // An older tap was stored, or the server knows better (422: already recorded on
                // another device): the rest of the page has to follow.
                const stale = storedBefore.delete(form) || error?.status === 422;
                if (stale && form.hasAttribute('data-instant-refresh')) refreshFor(form);
                if (error?.name !== 'AbortError') { fail(form, button, oldest); return; }
                // No answer in time for a tap that cannot wait in the outbox: it may still have
                // been stored, so ask the server, and say it was not saved when the server does
                // not answer that either.
                unchecked.push(() => fail(form, button, oldest));
                refresh();
            })
            .finally(() => {
                count(-1);
                if (first && --firstInFlight === 0) goOn();
                if (refreshWanted) refresh();
            });
        queue.set(form, sent);
    }, true);

    showWaiting();
})();
