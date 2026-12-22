// Offline mode on top of the service worker (wwwroot/sw.js, ADR 0017):
//  - registers the service worker, which stores visited recipes and the shopping list;
//  - shows a quiet "offline" pill while the device has no connection;
//  - asks the service worker to store favourites and recipes on the shopping list,
//    and names the recipe being read for the list on /offline;
//  - on /offline lists the recipes stored on this device;
//  - ticks off shopping list lines right away, also without a connection: changes wait in
//    localStorage as explicit states (line -> done) and are sent to /shopping/sync as
//    soon as the server is reachable. The last word per line wins (replaying is harmless);
//  - keeps own lines typed in without a connection (with an id made on the device, so a
//    replay adds them once, and the department picked in the form) and sends them along
//    with the ticks;
//  - moves a line to another market ("Wo kaufen?" in the item sheet, 48b2) without a
//    connection: the line's market waits as an explicit state (line -> market id, '' =
//    anywhere) and goes along with the ticks; the sections follow once it is through;
//  - keeps "Immer im Haus" switched in the list's item sheet without a connection as an
//    explicit state per line key and sends it with the next sync;
//  - notes when each line was ticked off (line -> time) and sends how long ago with the ticks,
//    so the list learns the household's walk through the store, offline trips included (ADR 0079).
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
        // Only the service worker answers the index: without one controlling the page (the
        // first visit, or /offline opened directly) the server would answer 404.
        if (!list || !sw?.controller) return;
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
    const tickPath = '/shopping/tick';
    const syncPath = '/shopping/sync';
    const ownPath = '/shopping/own';
    const marketPath = '/shopping/line-market';
    const storeKey = 'dao-shop-pending';
    const ownKey = 'dao-shop-own';
    const marketKey = 'dao-shop-market';
    const staplePath = '/shopping/staples';
    const stapleKey = 'dao-shop-staples';
    const walkKey = 'dao-shop-walk';
    const maxNameLength = 80; // ShoppingListStore.MaxNameLength
    const syncDelayMs = 400;
    // Online, a tick is normally through well within this: only then is "not synced yet"
    // worth saying. Offline, or after a failed send, the hint shows right away.
    const quietMs = 4000;

    // Line -> state maps in localStorage: the ticks (line -> done) and the markets (line -> id).
    const readMap = name => {
        try {
            const map = JSON.parse(localStorage.getItem(name) ?? '{}');
            return map && typeof map === 'object' && !Array.isArray(map) ? map : {};
        } catch { return {}; }
    };
    const writeMap = (name, map) => {
        try {
            if (Object.keys(map).length) localStorage.setItem(name, JSON.stringify(map));
            else localStorage.removeItem(name);
        } catch { /* storage full or blocked: the change stays on screen only */ }
    };
    const readPending = () => readMap(storeKey);
    const writePending = pending => writeMap(storeKey, pending);
    const readWalk = () => readMap(walkKey);
    const writeWalk = walk => writeMap(walkKey, walk);
    const readMarkets = () => readMap(marketKey);
    const writeMarkets = markets => writeMap(marketKey, markets);

    const readOwn = () => {
        try {
            const own = JSON.parse(localStorage.getItem(ownKey) ?? '[]');
            return Array.isArray(own) ? own.filter(o => o && typeof o.id === 'string' && typeof o.name === 'string') : [];
        } catch { return []; }
    };
    const writeOwn = own => {
        try {
            if (own.length) localStorage.setItem(ownKey, JSON.stringify(own));
            else localStorage.removeItem(ownKey);
        } catch { /* storage full or blocked: the line is not kept */ }
    };
    // Staples switched offline: line key -> { name, department, on }; the last switch wins.
    const readStaples = () => {
        try {
            const staples = JSON.parse(localStorage.getItem(stapleKey) ?? '{}') ?? {};
            return Object.fromEntries(Object.entries(staples).filter(([, s]) => s && typeof s.name === 'string' && typeof s.on === 'boolean'));
        } catch { return {}; }
    };
    const writeStaples = staples => {
        try {
            if (Object.keys(staples).length) localStorage.setItem(stapleKey, JSON.stringify(staples));
            else localStorage.removeItem(stapleKey);
        } catch { /* storage full or blocked: the switch is not kept */ }
    };

    const hasPending = () => Object.keys(readPending()).length > 0 || readOwn().length > 0
        || Object.keys(readMarkets()).length > 0 || Object.keys(readStaples()).length > 0;

    const newId = () => crypto.randomUUID?.()
        ?? `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 12)}`;

    // Own lines waiting to be sent, as quiet rows above the list (not tickable yet).
    const showOwn = () => {
        const list = $('[data-shop-queued]');
        if (!list) return;
        const note = list.dataset.note ?? '';
        const own = readOwn();
        list.replaceChildren(...own.map(({ name }) => {
            const li = document.createElement('li');
            const row = document.createElement('div');
            row.className = 'shop-item shop-item--queued';
            const check = document.createElement('span');
            check.className = 'shop-item__check';
            check.setAttribute('aria-hidden', 'true');
            const body = document.createElement('span');
            body.className = 'shop-item__body';
            const title = document.createElement('span');
            title.className = 'shop-item__name';
            title.textContent = name;
            const hint = document.createElement('span');
            hint.className = 'shop-item__note';
            hint.textContent = note;
            body.append(title, hint);
            row.append(check, body);
            li.append(row);
            return li;
        }));
        list.hidden = own.length === 0;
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
        // A line moved offline: its sheet opener carries the new market, so the item sheet
        // shows it pressed (js/shop-move.js); the line moves section once the sync is through.
        const markets = readMarkets();
        for (const opener of $$('[data-move-key]:not(input)')) {
            const key = opener.dataset.moveKey;
            opener.dataset.serverMarket ??= opener.dataset.moveMarket ?? '';
            const market = key in markets ? markets[key] : opener.dataset.serverMarket;
            if (market) opener.dataset.moveMarket = market;
            else delete opener.dataset.moveMarket;
        }
        showOwn();
        showStaples();
        showWaiting();
    };

    // The item sheet's switch (js/shop-move.js reads data-staple-keys when it opens) shows the
    // staples switched on this device on top of the ones the page was rendered with.
    const showStaples = () => {
        const staples = readStaples();
        for (const form of $$(`form[action="${staplePath}"][data-staple-keys]`)) {
            const server = form.dataset.serverStapleKeys ??= form.dataset.stapleKeys ?? '';
            const keys = new Set(server.split('|').filter(Boolean));
            for (const [key, { on }] of Object.entries(staples)) {
                if (on) keys.add(key);
                else keys.delete(key);
            }
            form.dataset.stapleKeys = [...keys].join('|');
        }
    };

    // The "not synced yet" hint: only for changes that really stay on the device.
    let quietTimer;
    let overdue = false;
    const showWaiting = () => {
        const pending = hasPending();
        if (!pending) {
            clearTimeout(quietTimer);
            quietTimer = undefined;
            overdue = false;
        } else if (navigator.onLine && !overdue && quietTimer === undefined) {
            quietTimer = setTimeout(() => { quietTimer = undefined; overdue = true; showWaiting(); }, quietMs);
        }
        const waiting = $('[data-shop-pending]');
        if (waiting) waiting.hidden = !pending || (navigator.onLine && !overdue);
    };

    const token = root => root.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';

    // A stored page may carry an old antiforgery token: fetch a fresh one once.
    const freshToken = async () => {
        const res = await fetch('/shopping', { cache: 'no-store', credentials: 'same-origin' });
        return token(new DOMParser().parseFromString(await res.text(), 'text/html'));
    };

    const send = (pending, own, markets, staples, walk, antiforgery) => {
        const body = new URLSearchParams(); // not multipart: sw.js carries only plain forms and learns when they are through
        body.append('__RequestVerificationToken', antiforgery);
        for (const [key, done] of Object.entries(pending)) {
            body.append('key', key);
            body.append('done', String(done));
        }
        for (const { id, name, department } of own) {
            body.append('ownId', id);
            body.append('ownName', name);
            body.append('ownDepartment', typeof department === 'string' ? department : ''); // '' = automatic
        }
        for (const [key, market] of Object.entries(markets)) {
            body.append('marketKey', key);
            body.append('market', typeof market === 'string' ? market : ''); // '' = anywhere
        }
        for (const { name, department, on } of Object.values(staples)) {
            body.append('stapleName', name);
            body.append('stapleDepartment', typeof department === 'string' ? department : '');
            body.append('stapleOn', String(on));
        }
        const now = Date.now();
        for (const [key, at] of Object.entries(walk)) {
            if (typeof at !== 'number' || pending[key] !== true) continue; // only with its tick
            body.append('walkKey', key);
            body.append('walkAgo', String(Math.max(0, Math.round(now - at))));
        }
        return fetch(syncPath, { method: 'POST', body, credentials: 'same-origin' });
    };

    let syncTimer;
    let syncing = false;
    const scheduleSync = () => { clearTimeout(syncTimer); syncTimer = setTimeout(sync, syncDelayMs); };

    const sync = async () => {
        const pending = readPending();
        const own = readOwn();
        const markets = readMarkets();
        const staples = readStaples();
        const walk = readWalk();
        if (syncing || !navigator.onLine || !hasPending()) return;
        syncing = true;
        let sent = false;
        try {
            let res = await send(pending, own, markets, staples, walk, token(document));
            if (res.status === 400) res = await send(pending, own, markets, staples, walk, await freshToken());
            if (res.ok) {
                // Drop what was sent, unless the line was tapped again meanwhile.
                const now = readPending();
                for (const [key, done] of Object.entries(pending)) if (now[key] === done) delete now[key];
                writePending(now);
                const nowWalk = readWalk();
                for (const [key, at] of Object.entries(walk)) if (nowWalk[key] === at && !(key in now)) delete nowWalk[key];
                writeWalk(nowWalk);
                const nowMarkets = readMarkets();
                for (const [key, market] of Object.entries(markets)) if (nowMarkets[key] === market) delete nowMarkets[key];
                writeMarkets(nowMarkets);
                const sentIds = new Set(own.map(o => o.id));
                writeOwn(readOwn().filter(o => !sentIds.has(o.id)));
                const nowStaples = readStaples();
                for (const [key, { on }] of Object.entries(staples)) if (nowStaples[key]?.on === on) delete nowStaples[key];
                writeStaples(nowStaples);
                sent = true;
            }
        } catch {
            // Still no connection: the changes wait for the next "online" or page load.
        } finally {
            syncing = false;
        }
        if (!sent) { overdue = true; showWaiting(); return; }
        if (hasPending()) { scheduleSync(); return; }
        window.dispatchEvent(new Event('dao:synced')); // js/app.js reopens the live stream now
        // Show the server's list (sorted, other people's changes) once everything is through.
        if (location.pathname === '/shopping' && window.Blazor) {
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
        // When it was ticked: the walk through the store is learnt from it (ADR 0079).
        const walk = readWalk();
        if (done) walk[key] = Date.now();
        else delete walk[key];
        writeWalk(walk);
        applyPending();
        scheduleSync();
    }, true);

    // Own lines typed in without a connection wait on the device instead of failing.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (navigator.onLine || !(form instanceof HTMLFormElement) || form.getAttribute('action') !== ownPath) return;
        const input = form.elements.name;
        const name = (input?.value ?? '').trim().slice(0, maxNameLength);
        e.preventDefault();
        e.stopImmediatePropagation();
        if (!name) return;
        const department = form.elements.department?.value ?? '';
        writeOwn([...readOwn(), { id: newId(), name, department }]);
        input.value = '';
        if (form.elements.department) form.elements.department.value = ''; // back to automatic, like after a save online
        applyPending();
    }, true);

    // A line moved to another market without a connection waits on the device (48b2); online,
    // the form posts as usual and the page shows the new sections right away.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (navigator.onLine || !(form instanceof HTMLFormElement) || form.getAttribute('action') !== marketPath) return;
        const key = form.elements.key?.value;
        const chip = e.submitter;
        e.preventDefault();
        e.stopImmediatePropagation();
        if (!key || !chip || chip.name !== 'market') return;
        writeMarkets({ ...readMarkets(), [key]: chip.value });
        applyPending();
        form.closest('[popover]')?.hidePopover?.();
    }, true);

    // "Immer im Haus" in the list's item sheet without a connection: kept as an explicit state,
    // the switch stays as set and the sheet closes, as it does after a post online.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (navigator.onLine || !(form instanceof HTMLFormElement) || form.getAttribute('action') !== staplePath
            || !form.hasAttribute('data-staple-keys')) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        const key = form.elements.key?.value ?? '';
        const name = (form.elements.name?.value ?? '').trim().slice(0, maxNameLength);
        if (key && name) {
            const staples = readStaples();
            delete staples[key]; // re-added last: the order of the switches is kept
            writeStaples({ ...staples, [key]: { name, department: form.elements.department?.value ?? '', on: form.elements.staple?.checked === true } });
        }
        try { form.closest('[popover]')?.hidePopover(); } catch { /* no popover support */ }
        applyPending();
    }, true);

    if (window.dao) window.dao.pendingSync = hasPending;

    const refresh = () => {
        showOnline();
        applyPending();
        fillStored();
        keepLinks();
        nameRecipe();
        scheduleSync();
    };

    window.addEventListener('online', refresh);
    window.addEventListener('offline', () => { showOnline(); showWaiting(); });
    window.addEventListener('pageshow', refresh);
    window.Blazor?.addEventListener('enhancedload', refresh);
    refresh();
})();
