// Offline mode on top of the service worker (wwwroot/sw.js, ADR 0017):
//  - registers the service worker, which stores visited recipes and the shopping list;
//  - shows a quiet "offline" pill while the device has no connection;
//  - asks the service worker to store favourites and recipes on the shopping list,
//    and names the recipe being read for the list on /offline;
//  - on /offline lists the recipes stored on this device;
//  - ticks off shopping list lines right away, also without a connection: changes wait in the
//    outbox (js/outbox.js) as explicit states per line and go to /shopping/sync as soon as the
//    server is reachable. The last word per line wins (replaying is harmless);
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
        // A copy of the page from before an update may lack the section and hide the list itself.
        list.hidden = recipes.length === 0;
        const section = $('[data-offline-stored]');
        if (section) section.hidden = list.hidden;
    };

    // Shopping list: tick off now, send when possible ---------------------------------
    const tickPath = '/shopping/tick';
    const syncPath = '/shopping/sync';
    const ownPath = '/shopping/own';
    const marketPath = '/shopping/line-market';
    const staplePath = '/shopping/staples';
    const maxNameLength = 80; // ShoppingListStore.MaxNameLength
    // Online, a tick is normally through well within this: only then is "not synced yet"
    // worth saying. Offline, or after a failed send, the hint shows right away.
    const quietMs = 4000;

    // Each change is an entry of the outbox (js/outbox.js) with the fields /shopping/sync takes;
    // its key names the kind and the line, so the last word per line replaces the one before.
    const outbox = window.dao.outbox;
    const change = (kind, key, fields, more = {}) =>
        ({ path: syncPath, batch: true, key: `${kind}:${key}`, fields: Object.entries(fields), ...more });
    const kindOf = (kind, entries) => entries
        .filter(e => e.path === syncPath && e.key?.startsWith(kind + ':'))
        .map(e => [e.key.slice(kind.length + 1), Object.fromEntries(e.fields)]);
    const waiting = kind => kindOf(kind, outbox.list());

    const readPending = () => Object.fromEntries(waiting('tick').map(([key, f]) => [key, f.done === 'true']));
    const readMarkets = () => Object.fromEntries(waiting('market').map(([key, f]) => [key, f.market]));
    const readStaples = () => waiting('staple').map(([key, f]) => [key, f.stapleOn === 'true']);
    const readOwn = () => waiting('own').map(([, f]) => f.ownName);
    const hasPending = () => outbox.list().some(e => e.path === syncPath);

    // When it was ticked goes along: the walk through the store is learnt from it (ADR 0079).
    const tickChange = (key, done, more = {}) => change('tick', key,
        { key, done: String(done), ...(done ? { walkKey: key } : {}) }, done ? { ago: 'walkAgo', ...more } : more);
    const ownChange = (id, name, department) =>
        change('own', id, { ownId: id, ownName: name, ownDepartment: department }); // '' = automatic
    const marketChange = (key, market) => change('market', key, { marketKey: key, market }); // '' = anywhere
    const stapleChange = (key, name, department, on) =>
        change('staple', key, { stapleName: name, stapleDepartment: department, stapleOn: String(on) });

    // Changes a phone kept before there was one outbox move into it once. The old
    // keys go only when the outbox holds all of them.
    const moveOld = () => {
        const names = ['dao-shop-pending', 'dao-shop-own', 'dao-shop-market', 'dao-shop-staples', 'dao-shop-walk'];
        const read = name => {
            try {
                const kept = JSON.parse(localStorage.getItem(name) ?? 'null');
                return kept && typeof kept === 'object' ? kept : {};
            } catch { return {}; }
        };
        const [ticks, own, markets, staples, walk] = names.map(read);
        const known = new Set(outbox.list().map(e => e.key)); // changed again since a move that failed
        const changes = [
            ...Object.entries(ticks).map(([key, done]) => tickChange(key, done === true, typeof walk[key] === 'number' ? { at: walk[key] } : {})),
            ...Object.values(own).filter(o => o?.id && o.name).map(o => ownChange(String(o.id), String(o.name), o.department ?? '')),
            ...Object.entries(markets).map(([key, market]) => marketChange(key, String(market ?? ''))),
            ...Object.entries(staples).filter(([, s]) => s?.name).map(([key, s]) => stapleChange(key, s.name, s.department ?? '', s.on === true)),
        ].filter(c => !known.has(c.key));
        if (changes.length && !outbox.addAll(changes)) return;
        try { names.forEach(name => localStorage.removeItem(name)); } catch { /* storage blocked */ }
    };

    // Own lines waiting to be sent, as quiet rows above the list (not tickable yet). Those the
    // server has by now stay until a re-render shows them in the list.
    let storedOwn = [];
    const showOwn = () => {
        const list = $('[data-shop-queued]');
        if (!list) return;
        const note = list.dataset.note ?? '';
        const own = [...storedOwn, ...readOwn()];
        list.replaceChildren(...own.map(name => {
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

    // Shows the waiting changes on the (possibly stored, older) page. restored: put back as the
    // page opens, so without the motion of a tap (css/character.css).
    const applyPending = (restored = false) => {
        const pending = readPending();
        for (const form of tickForms()) {
            const key = form.elements.key?.value;
            const button = form.querySelector('button');
            if (!key || !button) continue;
            const serverDone = button.dataset.serverDone ??= button.getAttribute('aria-pressed') ?? 'false';
            const done = key in pending ? pending[key] : serverDone === 'true';
            if (done !== button.classList.contains('shop-item--done')) button.classList.toggle('shop-item--restored', restored);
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
            for (const [key, on] of staples) {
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
        const hint = $('[data-shop-pending]');
        if (hint) hint.hidden = !pending || (navigator.onLine && !overdue);
    };

    window.addEventListener('dao:unsent', () => { overdue = true; showWaiting(); });
    // The server has these now: they are what the page falls back to until it re-renders.
    window.addEventListener('dao:sent', e => {
        const ticks = Object.fromEntries(kindOf('tick', e.detail.entries).map(([key, f]) => [key, f.done]));
        for (const form of tickForms()) {
            const button = form.querySelector('button');
            if (button && form.elements.key?.value in ticks) button.dataset.serverDone = ticks[form.elements.key.value];
        }
        if ($('[data-shop-queued]')) storedOwn.push(...kindOf('own', e.detail.entries).map(([, f]) => f.ownName));
        const markets = Object.fromEntries(kindOf('market', e.detail.entries).map(([key, f]) => [key, f.market]));
        for (const opener of $$('[data-move-key]:not(input)')) {
            if (opener.dataset.moveKey in markets) opener.dataset.serverMarket = markets[opener.dataset.moveKey];
        }
        for (const form of $$(`form[action="${staplePath}"][data-staple-keys]`)) {
            const keys = new Set((form.dataset.serverStapleKeys ?? form.dataset.stapleKeys ?? '').split('|').filter(Boolean));
            for (const [key, f] of kindOf('staple', e.detail.entries)) {
                if (f.stapleOn === 'true') keys.add(key);
                else keys.delete(key);
            }
            form.dataset.serverStapleKeys = [...keys].join('|');
        }
    });
    window.addEventListener('dao:synced', e => {
        applyPending();
        // Show the server's list (sorted, other people's changes) once everything is through.
        if (!e.detail.paths.includes(syncPath) || location.pathname !== '/shopping' || !window.Blazor) return;
        e.preventDefault();
        window.dao.refresh();
    });

    // The last open line was ticked on this page: "all done" then rises in (css/motion.css) once
    // the server's list shows it, after a trip offline too. Never when the page opens like that,
    // when somebody else ticked the last line, or when it stayed on screen (a done line unticked
    // and ticked again before the change was sent).
    let lastTicked = false;
    let allDoneShown = !!$('[data-shop-all-done]');
    const allTicked = () => tickForms().every(form => form.querySelector('button')?.getAttribute('aria-pressed') === 'true');
    const riseAllDone = () => {
        const allDone = $('[data-shop-all-done]');
        if (lastTicked && !allDoneShown) allDone?.setAttribute('data-just-emptied', '');
        allDoneShown = !!allDone;
        lastTicked &&= !allDone && location.pathname === '/shopping' && allTicked();
    };
    document.addEventListener('animationend', e => {
        if (e.target instanceof Element) e.target.closest('[data-just-emptied]')?.removeAttribute('data-just-emptied');
    });

    // Runs before js/app.js and Blazor see the submit: no round trip per tap.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || form.getAttribute('action') !== tickPath) return;
        const key = form.elements.key?.value;
        if (!key) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        const done = form.querySelector('button')?.getAttribute('aria-pressed') !== 'true';
        outbox.add(tickChange(key, done));
        applyPending();
        lastTicked = allTicked();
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
        outbox.add(ownChange(outbox.newId(), name, department));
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
        outbox.add(marketChange(key, chip.value));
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
        if (key && name) outbox.add(stapleChange(key, name, form.elements.department?.value ?? '', form.elements.staple?.checked === true));
        try { form.closest('[popover]')?.hidePopover(); } catch { /* no popover support */ }
        applyPending();
    }, true);

    const refresh = () => {
        showOnline();
        applyPending(true);
        fillStored();
        keepLinks();
        nameRecipe();
    };

    window.addEventListener('online', refresh);
    window.addEventListener('offline', () => { showOnline(); showWaiting(); });
    window.addEventListener('pageshow', refresh);
    window.Blazor?.addEventListener('enhancedload', () => { storedOwn = []; refresh(); riseAllDone(); });
    moveOld();
    refresh();
})();
