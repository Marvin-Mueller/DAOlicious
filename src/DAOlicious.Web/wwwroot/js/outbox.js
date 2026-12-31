// The device's outbox (ADR 0089, docs/plans/instant.md 53c): every tap that has not reached the
// server waits here and is sent in the order of the taps once the server answers again, also
// after a reload. Used by js/instant.js (hearts, stars, ...) and js/offline.js (shopping list).
//
// localStorage "dao-outbox": [{ id, path, fields: [[name, value], ...], at, key?, batch?, ago? }]
//  - id is made on the device; the server runs an id once (Pwa/InstantReplays.cs), so sending
//    again after a lost answer is harmless;
//  - fields carry explicit states, never toggles, and no antiforgery token (added on sending);
//  - at is the time of the tap;
//  - key names what the entry sets: a newer entry with the same path and key replaces it;
//  - batch: neighbouring entries of the same path go out as one post (the sync of the shopping
//    list takes lists of fields); ago names a field that gets the milliseconds since the tap.
// An entry that has to wait holds back only its own path; without a connection all of them wait.
// Events on window, in every open tab (only one tab sends):
//  - "dao:sent" after each stored post (detail.entries);
//  - "dao:synced" once everything of some paths is through or a tap of theirs was refused
//    (detail.paths, detail.refused: those with a refused tap); a listener that re-renders the
//    page calls preventDefault, so the "not saved" message outlives that re-render;
//  - "dao:refused" when a tap was refused but the page could not re-render now;
//  - "dao:unsent" when a try failed and entries keep waiting.
(() => {
    const storeKey = 'dao-outbox';
    const maxBatch = 200; // well below ShoppingSync.MaxChanges
    const maxRefusals = 5;
    const sendDelayMs = 400;
    const timeoutMs = 20000;
    const restartMs = 50000; // longer than the service worker repeats a post (sw.js, RESTART_WAIT_MS)
    const retryMs = [10000, 30000, 60000];

    const list = () => {
        try {
            const entries = JSON.parse(localStorage.getItem(storeKey) ?? '[]');
            return Array.isArray(entries) ? entries.filter(e => e && typeof e.path === 'string' && Array.isArray(e.fields)) : [];
        } catch { return []; }
    };
    // False when the browser keeps nothing (storage full or blocked).
    const write = entries => {
        try {
            if (entries.length) localStorage.setItem(storeKey, JSON.stringify(entries));
            else localStorage.removeItem(storeKey);
            return true;
        } catch { return false; }
    };

    const newId = () => crypto.randomUUID?.()
        ?? `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 12)}`;

    // By time of the tap: a post that failed late still goes before the taps made after it.
    // All of them or none are kept.
    const addAll = added => {
        const full = added.map(entry => ({ id: newId(), at: Date.now(), ...entry }));
        const others = list().filter(e => !full.some(f => f.key && e.key === f.key && e.path === f.path));
        const stored = write([...others, ...full].sort((a, b) => a.at - b.at));
        if (stored) schedule();
        return stored;
    };
    const add = entry => addAll([entry]);

    const tabs = typeof BroadcastChannel === 'function' ? new BroadcastChannel(storeKey) : null;

    // "Not saved" shows where the person looks: a tab in the background keeps it until it is
    // looked at, unless another tab has said it by then.
    let owed = false;
    const tell = rerenders => {
        owed = document.visibilityState === 'hidden';
        if (owed) return;
        tabs?.postMessage({ type: 'told' });
        window.dao.showError?.(document.getElementById('dao-texts')?.dataset.textNotSaved ?? '', '', null, rerenders);
    };
    document.addEventListener('visibilitychange', () => { if (owed) tell(false); });

    const dispatch = (type, detail) => {
        const rerenders = !window.dispatchEvent(new CustomEvent(type, { detail, cancelable: true }));
        if (detail.tell) tell(rerenders);
    };
    const announce = (type, detail = {}) => {
        tabs?.postMessage({ type, detail });
        dispatch(type, detail);
    };
    tabs?.addEventListener('message', e => {
        if (e.data.type === 'told') owed = false;
        else dispatch(e.data.type, e.data.detail);
    });

    const token = root => root.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';

    // A stored page may carry an old antiforgery token: fetch a fresh one once.
    const freshToken = async () => {
        const res = await fetch('/shopping', { cache: 'no-store', credentials: 'same-origin' });
        return token(new DOMParser().parseFromString(await res.text(), 'text/html'));
    };

    const post = async (group, antiforgery) => {
        const [first] = group;
        const age = entry => String(Math.max(0, Math.round(Date.now() - entry.at)));
        // Url-encoded like a plain post: the service worker repeats only those through a restart.
        const body = new URLSearchParams();
        body.append('__RequestVerificationToken', antiforgery);
        for (const entry of group) {
            for (const [name, value] of entry.fields) body.append(name, value);
            if (entry.ago) body.append(entry.ago, age(entry));
        }
        const abort = new AbortController();
        let timer = setTimeout(() => abort.abort(), timeoutMs);
        const wait = e => {
            if (e.data?.type !== 'restarting') return;
            clearTimeout(timer);
            timer = setTimeout(() => abort.abort(), restartMs);
        };
        navigator.serviceWorker?.addEventListener('message', wait);
        try {
            return await fetch(first.path, {
                method: 'POST',
                body,
                credentials: 'same-origin',
                headers: first.batch ? {} : { 'X-DAO-Instant': '1', 'X-DAO-Action-Id': first.id, 'X-DAO-Action-Age': age(first) },
                signal: abort.signal,
            });
        } finally {
            clearTimeout(timer);
            navigator.serviceWorker?.removeEventListener('message', wait);
        }
    };

    const nextGroup = entries => {
        const [first] = entries;
        if (!first.batch) return [first];
        const end = entries.findIndex(e => !e.batch || e.path !== first.path);
        return entries.slice(0, Math.min(end < 0 ? entries.length : end, maxBatch));
    };

    // Sends one group: 'sent', 'refused' (the server will never take it), 'waiting' (other paths
    // may still go) or 'stopped' (nothing gets through now).
    const deliver = async group => {
        let res;
        try {
            res = await post(group, token(document));
            if (res.status === 400) res = await post(group, await freshToken());
        } catch (error) {
            return error?.name === 'AbortError' ? 'waiting' : 'stopped'; // no answer in time, or no connection
        }
        if (res.ok && !res.redirected) return 'sent';
        // Signed out (a redirect or 401/403) or too many.
        if (res.redirected || [401, 403, 429].includes(res.status)) return 'stopped';
        // Still running (409) or a server in trouble: later. A 400 may still be an old token from
        // a stored page, so it gets a few tries.
        if (res.status >= 500 || [408, 409, 425].includes(res.status)) return 'waiting';
        if (res.status !== 400) return 'refused';
        const ids = new Set(group.map(e => e.id));
        const refusals = (group[0].refusals ?? 0) + 1;
        write(list().map(e => ids.has(e.id) ? { ...e, refusals } : e));
        return refusals >= maxRefusals ? 'refused' : 'waiting';
    };

    let timer;
    let failures = 0;
    let running = false;
    const schedule = (delay = sendDelayMs) => { clearTimeout(timer); timer = setTimeout(flush, delay); };

    const through = new Set(); // paths sent or refused, not announced as synced yet
    const refused = new Set(); // those of them with a refused entry
    let untold = false; // a refused tap the person has not heard of
    const sendAll = async () => {
        const held = new Set(); // paths with an entry that has to wait
        const next = () => list().filter(e => !held.has(e.path));
        let stopped = !navigator.onLine;
        for (let entries = next(); entries.length > 0 && !stopped; entries = next()) {
            const group = nextGroup(entries);
            const { path } = group[0];
            const result = await deliver(group);
            if (result === 'waiting') held.add(path);
            stopped = result === 'stopped' || !navigator.onLine;
            if (result !== 'sent' && result !== 'refused') continue;
            // By id: a line tapped again meanwhile is a new entry and stays.
            const ids = new Set(group.map(e => e.id));
            if (!write(list().filter(e => !ids.has(e.id)))) return;
            through.add(path);
            if (result === 'sent') { announce('dao:sent', { entries: group }); continue; }
            refused.add(path);
            untold = true;
        }
        const waiting = new Set(list().map(e => e.path));
        if (waiting.size) {
            announce('dao:unsent');
            if (navigator.onLine) schedule(retryMs[Math.min(failures++, retryMs.length - 1)]);
        } else {
            failures = 0;
        }
        const news = untold;
        untold = false;
        if (stopped) { // the page could not re-render now either: that follows with the next run
            if (news) announce('dao:refused', { tell: true });
            return;
        }
        // A refused tap does not wait for the rest of its path: the page shows it as stored.
        const paths = [...through].filter(path => !waiting.has(path) || refused.has(path));
        if (paths.length === 0) return;
        const failed = paths.filter(path => refused.has(path));
        paths.forEach(path => { through.delete(path); refused.delete(path); });
        announce('dao:synced', { paths, refused: failed, tell: news });
    };

    const flush = async () => {
        if (running || !navigator.onLine || (list().length === 0 && through.size === 0)) return;
        running = true;
        try {
            // One open tab at a time; the others find an empty outbox afterwards.
            if (navigator.locks) await navigator.locks.request(storeKey, sendAll);
            else await sendAll();
        } finally {
            running = false;
        }
        // Tapped after the last look: its own schedule may have met "running".
        if (failures === 0 && navigator.onLine && list().length > 0) schedule();
    };

    window.dao.outbox = { add, addAll, list, newId, flush: () => schedule(), token, freshToken }; // the last two: js/in-store.js
    window.dao.pendingSync = () => list().length > 0; // js/app.js opens the live stream after the sync

    ['online', 'pageshow'].forEach(type => window.addEventListener(type, () => { failures = 0; schedule(); }));
    window.Blazor?.addEventListener('enhancedload', () => schedule());
    schedule();
})();
