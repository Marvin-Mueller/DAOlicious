// Two people cook one recipe on two phones (docs/features/cooking-together.md), on top of js/cooking.js:
//  - each phone pages only through its own person's steps; "Weiter" marks a step done, "Zurück"
//    opens it again;
//  - the line below the bar says what the other person is doing, or that this step waits for them;
//  - whoever has no step left is offered the next one the other has not begun;
//  - the live stream (ADR 0089) says when something changed, the state comes from /cook-together.
// Every post names the step and its new state, so sending one twice changes nothing: what could
// not be sent waits on the page and goes out with the next try.
(() => {
    const path = '/cook-together';
    // Nobody touches the phone while the sauce simmers, but the other one's steps should still show.
    // On a page where nobody has started yet the usual ten minutes are enough (js/app.js).
    // The same for one person whose cooking may move to another device (js/cook-move.js).
    const idleMs = { together: 45 * 60_000, alone: 10 * 60_000 };
    const $ = (sel, root = document) => root.querySelector(sel);
    const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];
    const root = () => $('[data-together]');

    let plan = null; // { id, me, names, owners, done, waits, texts }
    let element = null; // the page the plan was read from
    let written = ''; // and what it said: a post back to this page patches the same element
    let shown = 0; // the screen on show, which a post back to this page forgets
    let resting = false;
    let offline = false;
    const unsent = new Map(); // 'done:3' or 'give:3' -> { path, fields }

    const count = () => plan.owners.length;
    const isDone = n => plan.done.includes(n);
    const owner = n => plan.owners[n - 1];
    const other = () => 1 - plan.me;
    const numbers = () => plan.owners.map((_, i) => i + 1);
    const openOf = person => numbers().filter(n => owner(n) === person && !isDone(n));

    // Posting ---------------------------------------------------------------------------
    let sending = false;
    let retry = 0;
    const flush = async () => {
        if (sending) return;
        sending = true;
        clearTimeout(retry);
        try {
            while (unsent.size) {
                const [key, item] = unsent.entries().next().value;
                const body = new FormData();
                body.set('__RequestVerificationToken', $('[data-together] input[name="__RequestVerificationToken"]')?.value ?? item.token);
                for (const [name, value] of Object.entries(item.fields)) body.set(name, value);
                const answer = await fetch(item.path, { method: 'POST', body, credentials: 'same-origin', keepalive: true });
                if (answer.status >= 500) throw new Error(String(answer.status));
                if (unsent.get(key) === item) unsent.delete(key);
            }
            offline = false;
            ask(); // what the other one did while ours was on its way, or a tap the server refused
        } catch {
            offline = true;
            retry = setTimeout(flush, 5000);
        } finally {
            sending = false;
        }
        render();
    };
    const post = (kind, n, fields) => {
        const token = $('[data-together] input[name="__RequestVerificationToken"]')?.value ?? '';
        unsent.set(`${kind}:${n}`, { path: `${path}/${kind}`, token, fields: { id: plan.id, screen: n, ...fields } });
        flush();
    };
    const mark = (n, done) => {
        if (isDone(n) === done) return;
        plan.done = done ? [...plan.done, n] : plan.done.filter(x => x !== n);
        post('done', n, { done: done ? '1' : '0' });
    };
    const give = (n, person) => {
        plan.owners[n - 1] = person;
        post('give', n, { person });
    };

    // Whose turn --------------------------------------------------------------------------
    const waitsFor = n => (plan.waits[n - 1] ?? []).filter(w => owner(w) === other() && !isDone(w));
    // A step the other person has not begun, best one that waits for nobody.
    const offer = () => {
        const later = openOf(other()).slice(1);
        const free = n => (plan.waits[n - 1] ?? []).every(isDone);
        return later.find(free) ?? later[0] ?? null;
    };
    const rest = on => {
        resting = on;
        const box = $('[data-together-rest]');
        if (box) box.hidden = !on;
        $('[data-cook]')?.classList.toggle('is-resting', on);
        if (on) window.scrollTo({ top: 0 });
    };
    const open = (n, push = true) => { rest(false); window.daoCook.show(n, push); };
    // The next own step, or the page that says there is none.
    const goOn = (push = true) => {
        const next = openOf(plan.me)[0];
        if (next) open(next, push); else rest(true);
        render();
    };

    // Called by js/cooking.js for every way to turn a step; false = nobody cooks along.
    const turn = delta => {
        if (!plan) return false;
        const at = window.daoCook.current();
        if (delta > 0) {
            if (resting) return true;
            if (at > 0 && owner(at) === plan.me) mark(at, true);
            if (plan.done.length === count()) finish(); else goOn();
            return true;
        }
        const before = numbers().filter(n => owner(n) === plan.me && (resting ? isDone(n) : n < at)).at(-1) ?? 0;
        if (before) mark(before, false);
        open(before);
        render();
        return true;
    };

    // Rendering ---------------------------------------------------------------------------
    const text = key => root()?.dataset[key] ?? '';
    const put = (el, value) => { if (el && el.textContent !== value) el.textContent = value; };
    const render = () => {
        if (!plan || !root()) return;
        const at = shown = window.daoCook.current();
        const blocked = !resting && at > 0 && !isDone(at) ? waitsFor(at) : [];
        const theirs = openOf(other())[0];
        const bar = $('[data-together-bar]');
        bar?.classList.toggle('cook-other--waits', blocked.length > 0);
        put($('[data-together-name]'), offline ? '' : blocked.length ? text('textWaits') : plan.names[other()]);
        put($('[data-together-now]'), offline ? text('textOffline') : blocked.length ? plan.texts[blocked[0] - 1] : theirs ? plan.texts[theirs - 1] : text('textFree'));
        const progress = $('[data-cook-bar]');
        if (progress) progress.style.width = `${share() * 100}%`;

        for (const row of $$('[data-together-row]')) {
            const n = Number(row.dataset.togetherRow);
            const who = $('[data-together-give]', row);
            row.classList.toggle('is-done', isDone(n));
            $('[data-together-done]', row).hidden = !isDone(n);
            who.disabled = isDone(n);
            put($('[data-together-who]', row), plan.names[owner(n)]);
        }

        const next = resting ? offer() : null;
        const card = $('[data-together-offer]');
        const take = $('[data-together-take]');
        if (card) card.hidden = !next;
        if (take) { take.hidden = !next; take.dataset.togetherTake = next ?? ''; }
        if (next) put($('[data-together-offer-text]'), plan.texts[next - 1]);
    };
    // The line on top counts what both have done, plus the step on screen.
    const share = () => plan ? Math.min(1, (plan.done.length + (resting ? 0 : 1)) / (count() + 1)) : null;

    // The server's state ------------------------------------------------------------------
    // Over, or not this recipe any more: the page goes back to one person's cooking, at the step
    // that is on screen. The screens are cut differently there, so the recipe's step counts.
    const leave = async last => {
        const steps = $$('[data-step]');
        const recipeStep = last ? null : steps[window.daoCook.current()]?.dataset.recipeStep ?? '0';
        // The end counts for the party that was cooked for, not for who is picked on this phone.
        const query = new URLSearchParams(location.search);
        query.set('ended', plan.id);
        rest(false);
        plan = element = null;
        unsent.clear();
        if (last) window.daoCookMove?.finished($('[data-cook]')?.dataset.cook);
        const landed = () => {
            window.Blazor.removeEventListener('enhancedload', landed);
            const now = $$('[data-step]');
            const to = recipeStep === null ? now.length - 1 : now.findIndex(li => li.dataset.recipeStep === recipeStep);
            // Finished: the last screen opens like any page, turning to it would begin a cooking (js/cook-move.js).
            window.daoCook.show(Math.max(0, to), !last);
            if (last) history.replaceState(history.state, '', `${location.pathname}${location.search}#schritt-${now.length - 1}`);
        };
        window.Blazor.addEventListener('enhancedload', landed);
        window.Blazor.navigateTo(`${location.pathname}?${query}`, { replaceHistoryEntry: true });
    };
    const finish = async () => { await flush(); if (plan && !unsent.size) leave(true); };

    let asking = false;
    let askAgain = false;
    const ask = async () => {
        if (asking) { askAgain = true; return; }
        asking = true;
        try {
            const answer = await fetch(path, { credentials: 'same-origin', cache: 'no-store', headers: { accept: 'application/json' } });
            if (answer.redirected || !answer.ok) return;
            take(answer.status === 204 ? null : await answer.json());
        } catch { /* offline: the stream asks again once it is back */ } finally {
            asking = false;
            if (askAgain) { askAgain = false; ask(); }
        }
    };
    const take = state => {
        if (!plan) {
            // This phone has the recipe open and the other one has just started.
            const start = $('[data-together-start]');
            if (start && state?.recipeId === start.dataset.togetherStart && state.id !== start.dataset.togetherSkip && !$(':popover-open')) {
                window.Blazor.navigateTo(location.pathname + location.search, { replaceHistoryEntry: true });
            }
            return;
        }
        if (state?.id !== plan.id) {
            // The last step was the other one's: both see how it ends.
            leave(openOf(plan.me).length === 0);
            return;
        }
        if (unsent.size) return; // our own taps are newer; their post raises the next change
        plan.owners = [...state.owners];
        plan.done = [...state.done];
        const at = window.daoCook.current();
        const mine = at === 0 || owner(at) === plan.me;
        // The step on screen went to the other person, or a first one came in.
        if ((resting && openOf(plan.me).length) || (!resting && !mine)) goOn();
        render();
    };

    // The stream of the household's changes. The cooking page holds the page's own one back
    // (data-live-hold), a refresh would take the step off the screen.
    let source = null;
    let idle = 0;
    let lastUse = Date.now();
    let reopen = 0;
    const listen = () => {
        clearTimeout(idle);
        clearTimeout(reopen);
        const cooking = plan || window.daoCookMove?.cooking();
        const limit = cooking ? idleMs.together : idleMs.alone;
        const left = limit - (Date.now() - lastUse);
        const wanted = (plan || $('[data-together-start]') || window.daoCookMove?.open()) && document.visibilityState === 'visible' && navigator.onLine && left > 0;
        if (!wanted) { source?.close(); source = null; return; }
        idle = setTimeout(listen, left);
        if ((source && source.readyState !== EventSource.CLOSED) || typeof EventSource !== 'function') return;
        const live = source = new EventSource('/live');
        live.onmessage = () => { if (live === source) { lastUse = plan ? Date.now() : lastUse; document.dispatchEvent(new CustomEvent('dao-household')); ask(); } };
        live.onerror = () => {
            if (live === source && live.readyState === EventSource.CLOSED) reopen = setTimeout(listen, 5000);
        };
    };

    // The page was written before these taps arrived.
    const keepUnsent = () => {
        for (const { path: to, fields } of unsent.values()) {
            const n = fields.screen;
            if (to.endsWith('/give')) plan.owners[n - 1] = fields.person;
            else plan.done = [...plan.done.filter(x => x !== n), ...(fields.done === '1' ? [n] : [])];
        }
    };

    // patched: the page was written anew, even when it says the same as before.
    const init = (patched = false) => {
        const page = root();
        const says = page?.dataset.together ?? '';
        if (patched || page !== element || says !== written || !page) {
            const before = plan;
            element = page;
            written = says;
            plan = page ? JSON.parse(says) : null;
            resting = false;
            if (plan && plan.id === before?.id) keepUnsent(); else unsent.clear();
            if (plan) {
                // Opened anew in the middle: on with the own next step, else with laying things out.
                // The address says so too, js/cooking.js reads it whenever the page comes back.
                const begun = /^#schritt-[1-9]/.test(location.hash) || (plan.id === before?.id && shown > 0) || plan.done.some(n => owner(n) === plan.me);
                if (begun || openOf(plan.me).length === 0) goOn(false); else open(0, false);
                history.replaceState(history.state, '', `${location.pathname}${location.search}#schritt-${window.daoCook.current()}`);
            }
        }
        render();
        listen();
    };

    window.daoCookTogether = { turn, share };

    document.addEventListener('click', e => {
        if (!plan) return;
        const giving = e.target.closest?.('[data-together-give]');
        const taking = e.target.closest?.('[data-together-take]');
        if (giving) {
            const n = Number(giving.dataset.togetherGive);
            give(n, 1 - owner(n));
            const at = window.daoCook.current();
            if ((at > 0 && owner(at) !== plan.me) || (resting && openOf(plan.me).length)) goOn();
            render();
        } else if (taking) {
            give(Number(taking.dataset.togetherTake), plan.me);
            goOn();
        } else if (e.target.closest?.('[data-together-back]')) {
            turn(-1);
        } else if (e.target.closest?.('.cook-step__nav a:not([data-cook-go])')) {
            // "Fertig" on the last step: the other person may still have some.
            e.preventDefault();
            e.stopPropagation();
            turn(1);
        }
    }, true);
    // One person cannot take both parts: the other one moves over.
    document.addEventListener('change', e => {
        if (!e.target.matches?.('[data-together-role]')) return;
        const form = e.target.form;
        const twin = $$('[data-together-role]', form).filter(el => el.name !== e.target.name);
        if (twin.find(el => el.checked)?.value !== e.target.value) return;
        const free = twin.find(el => el.value !== e.target.value);
        if (free) free.checked = true;
    });
    for (const type of ['pointerdown', 'keydown']) {
        document.addEventListener(type, () => { lastUse = Date.now(); if (!source) listen(); }, { capture: true, passive: true });
    }
    for (const type of ['online', 'offline']) window.addEventListener(type, () => { if (unsent.size) flush(); listen(); });
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible') lastUse = Date.now(); listen(); });
    // After js/cooking.js, which comes later in the bundle and opens the step of the address first.
    const initLast = e => queueMicrotask(() => init(e?.type !== 'pageshow'));
    window.addEventListener('pageshow', initLast);
    window.Blazor?.addEventListener('enhancedload', () => initLast());
    initLast();
})();
