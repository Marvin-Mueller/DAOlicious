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
// Events on window: "dao:synced" once everything is through (detail.paths: what was sent),
// "dao:unsent" when a try failed and the entries keep waiting.
(() => {
    const storeKey = 'dao-outbox';
    const maxBatch = 200; // well below ShoppingSync.MaxChanges
    const maxRefusals = 5;
    const sendDelayMs = 400;
    const timeoutMs = 20000;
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
    const add = entry => {
        const full = { id: newId(), at: Date.now(), ...entry };
        const others = list().filter(e => !(full.key && e.key === full.key && e.path === full.path));
        const stored = write([...others, full].sort((a, b) => a.at - b.at));
        if (stored) schedule();
        return stored;
    };

    const token = root => root.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';

    // A stored page may carry an old antiforgery token: fetch a fresh one once.
    const freshToken = async () => {
        const res = await fetch('/shopping', { cache: 'no-store', credentials: 'same-origin' });
        return token(new DOMParser().parseFromString(await res.text(), 'text/html'));
    };

    const post = async (group, antiforgery) => {
        const [first] = group;
        const age = entry => String(Math.max(0, Math.round(Date.now() - entry.at)));
        const body = new FormData();
        body.append('__RequestVerificationToken', antiforgery);
        for (const entry of group) {
            for (const [name, value] of entry.fields) body.append(name, value);
            if (entry.ago) body.append(entry.ago, age(entry));
        }
        const abort = new AbortController();
        const timer = setTimeout(() => abort.abort(), timeoutMs);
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
        }
    };

    const nextGroup = entries => {
        const [first] = entries;
        if (!first.batch) return [first];
        const end = entries.findIndex(e => !e.batch || e.path !== first.path);
        return entries.slice(0, Math.min(end < 0 ? entries.length : end, maxBatch));
    };

    // Sends one group: 'sent', 'refused' (the server will never take it) or 'waiting'.
    const deliver = async group => {
        let res = await post(group, token(document));
        if (res.status === 400) res = await post(group, await freshToken());
        if (res.ok && !res.redirected) return 'sent';
        // Signed out (a redirect or 401/403), still running (409), too many (429) or a server in
        // trouble: later. A 400 may still be an old token from a stored page, so it gets a few tries.
        if (res.redirected || res.status >= 500 || [401, 403, 408, 409, 425, 429].includes(res.status)) return 'waiting';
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

    const sendAll = async () => {
        const paths = new Set();
        let refused = false;
        for (let entries = list(); entries.length > 0; entries = list()) {
            const group = nextGroup(entries);
            let result = 'waiting';
            try { result = navigator.onLine ? await deliver(group) : 'waiting'; } catch { /* no connection */ }
            if (result === 'waiting') {
                window.dispatchEvent(new Event('dao:unsent'));
                if (navigator.onLine) schedule(retryMs[Math.min(failures++, retryMs.length - 1)]);
                return;
            }
            // By id: a line tapped again meanwhile is a new entry and stays.
            const ids = new Set(group.map(e => e.id));
            if (!write(list().filter(e => !ids.has(e.id)))) return;
            paths.add(group[0].path);
            refused ||= result === 'refused';
        }
        failures = 0;
        if (refused) window.dao.showError?.(document.getElementById('dao-texts')?.dataset.textNotSaved ?? '', '', null);
        if (paths.size) window.dispatchEvent(new CustomEvent('dao:synced', { detail: { paths: [...paths] } }));
    };

    const flush = async () => {
        if (running || !navigator.onLine || list().length === 0) return;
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

    window.dao.outbox = { add, list, newId, flush: () => schedule() };
    window.dao.pendingSync = () => list().length > 0; // js/app.js opens the live stream after the sync

    ['online', 'pageshow'].forEach(type => window.addEventListener(type, () => { failures = 0; schedule(); }));
    window.Blazor?.addEventListener('enhancedload', () => schedule());
    schedule();
})();
