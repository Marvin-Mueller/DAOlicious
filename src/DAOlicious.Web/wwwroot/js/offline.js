// Offline mode on top of the service worker (wwwroot/sw.js, ADR 0017):
//  - registers the service worker, which stores visited recipes and the shopping list;
//  - shows a quiet "offline" pill while the device has no connection;
//  - asks the service worker to store favourites and recipes on the shopping list,
//    and names the recipe being read for the list on /offline;
//  - on /offline lists the recipes stored on this device;
//  - ticks off shopping list lines right away, also without a connection: changes wait in
//    localStorage as explicit states (line -> done) and are sent to /einkauf/abgleich as
//    soon as the server is reachable. The last word per line wins (replaying is harmless).
// Everything works without it: no service worker means the app simply needs a connection.
(() => {
    const sw = 'serviceWorker' in navigator ? navigator.serviceWorker : null;
    sw?.register('/sw.js').catch(() => { /* private mode or blocked: online only */ });

    const $ = sel => document.querySelector(sel);
    const $$ = sel => [...document.querySelectorAll(sel)];

    // Offline pill -------------------------------------------------------------------
    const showOnline = () => $$('[data-offline-bar]').forEach(el => { el.hidden = navigator.onLine; });

    // Keep favourites and recipes on the shopping list --------------------------------
    const keepLinks = async () => {
        if (!sw || !navigator.onLine) return;
        const links = $$('a[data-offline-keep]').map(a => ({
            href: a.getAttribute('href'),
            title: (a.querySelector('.row__title') ?? a).textContent.trim(),
        }));
        if (!links.length) return;
        const reg = await sw.ready;
        reg.active?.postMessage({ type: 'keep', links });
    };

    // The recipe being read gets its title in the list on /offline (stored by sw.js).
    const nameRecipe = async () => {
        const title = $('h1')?.textContent.trim();
        if (!sw || !title || !/^\/recipe\/[^/]+$/.test(location.pathname) || location.search) return;
        const reg = await sw.ready;
        reg.active?.postMessage({ type: 'title', path: location.pathname, title });
    };

    // Recipes stored on this device (/offline) ----------------------------------------
    const fillStored = async () => {
        const list = $('[data-offline-recipes]');
        if (!list || !sw) return;
        let recipes = [];
        try {
            const res = await fetch('/offline/index.json', { cache: 'no-store' });
            if (res.ok && (res.headers.get('content-type') ?? '').includes('json')) recipes = await res.json();
        } catch { /* no service worker yet */ }
        list.replaceChildren(...recipes.map(({ path, title }) => {
            const li = document.createElement('li');
            const a = document.createElement('a');
            a.href = path;
            a.className = 'row';
            const body = document.createElement('span');
            body.className = 'row__body';
            const name = document.createElement('span');
            name.className = 'row__title';
            name.textContent = title;
            body.append(name);
            a.append(body);
            li.append(a);
            return li;
        }));
        list.hidden = recipes.length === 0;
        const none = $('[data-offline-none]');
        if (none) none.hidden = recipes.length > 0;
    };

    // Shopping list: tick off now, send when possible ---------------------------------
    const tickPath = '/einkauf/abhaken';
    const syncPath = '/einkauf/abgleich';
    const storeKey = 'dao-shop-pending';
    const syncDelayMs = 400;

    const readPending = () => {
        try { return JSON.parse(localStorage.getItem(storeKey) ?? '{}') ?? {}; } catch { return {}; }
    };
    const writePending = pending => {
        try {
            if (Object.keys(pending).length) localStorage.setItem(storeKey, JSON.stringify(pending));
            else localStorage.removeItem(storeKey);
        } catch { /* storage full or blocked: the change stays on screen only */ }
    };

    const tickForms = () => $$(`form[action="${tickPath}"]`);

    // Shows the waiting changes on the (possibly stored, older) page.
    const applyPending = () => {
        const pending = readPending();
        for (const form of tickForms()) {
            const key = form.elements.key?.value;
            const button = form.querySelector('button');
            if (!key || !button) continue;
            const serverDone = button.dataset.serverDone ??= button.getAttribute('aria-pressed') ?? 'false';
            const done = key in pending ? pending[key] : serverDone === 'true';
            button.classList.toggle('shop-item--done', done);
            button.setAttribute('aria-pressed', String(done));
        }
        const waiting = $('[data-shop-pending]');
        if (waiting) waiting.hidden = Object.keys(pending).length === 0;
    };

    const token = root => root.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';

    // A stored page may carry an old antiforgery token: fetch a fresh one once.
    const freshToken = async () => {
        const res = await fetch('/einkauf', { cache: 'no-store', credentials: 'same-origin' });
        return token(new DOMParser().parseFromString(await res.text(), 'text/html'));
    };

    const send = (pending, antiforgery) => {
        const body = new FormData();
        body.append('__RequestVerificationToken', antiforgery);
        for (const [key, done] of Object.entries(pending)) {
            body.append('key', key);
            body.append('done', String(done));
        }
        return fetch(syncPath, { method: 'POST', body, credentials: 'same-origin' });
    };

    let syncTimer;
    let syncing = false;
    const scheduleSync = () => { clearTimeout(syncTimer); syncTimer = setTimeout(sync, syncDelayMs); };

    const sync = async () => {
        const pending = readPending();
        if (syncing || !navigator.onLine || !Object.keys(pending).length) return;
        syncing = true;
        let sent = false;
        try {
            let res = await send(pending, token(document));
            if (res.status === 400) res = await send(pending, await freshToken());
            if (res.ok) {
                // Drop what was sent, unless the line was tapped again meanwhile.
                const now = readPending();
                for (const [key, done] of Object.entries(pending)) if (now[key] === done) delete now[key];
                writePending(now);
                sent = true;
            }
        } catch {
            // Still no connection: the changes wait for the next "online" or page load.
        } finally {
            syncing = false;
        }
        if (!sent) return;
        if (Object.keys(readPending()).length) { scheduleSync(); return; }
        window.dispatchEvent(new Event('dao:synced')); // js/app.js reopens the live stream now
        // Show the server's list (sorted, other people's changes) once everything is through.
        if (location.pathname === '/einkauf' && window.Blazor) {
            window.dao?.remember();
            Blazor.navigateTo(location.pathname + location.search, { replaceHistoryEntry: true });
        } else {
            applyPending();
        }
    };

    // Runs before js/app.js and Blazor see the submit: no round trip per tap.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || form.getAttribute('action') !== tickPath) return;
        const key = form.elements.key?.value;
        if (!key) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        const done = form.querySelector('button')?.getAttribute('aria-pressed') !== 'true';
        writePending({ ...readPending(), [key]: done });
        applyPending();
        scheduleSync();
    }, true);

    if (window.dao) window.dao.pendingSync = () => Object.keys(readPending()).length > 0;

    const refresh = () => {
        showOnline();
        applyPending();
        fillStored();
        keepLinks();
        nameRecipe();
        scheduleSync();
    };

    window.addEventListener('online', refresh);
    window.addEventListener('offline', showOnline);
    window.addEventListener('pageshow', refresh);
    window.Blazor?.addEventListener('enhancedload', refresh);
    refresh();
})();
