// The camera of /scan stays open (ADR 0098, ScanKeep.razor). A barcode is answered below the
// picture, a photo is recognised while the picture goes on. One photo alone leads to its page as
// soon as it is read; only from the second catch on do they collect as rows. When a photo shows a
// fridge or cupboard, the camera takes further stills by itself while the person walks along it.
// Without this script the forms of the page do the same one at a time.
(() => {
    const pollMs = 1200;
    const maxSide = 1600; // what the model looks at; more only costs upload time
    const keep = () => document.querySelector('[data-scan-keep]');
    const part = name => keep()?.querySelector(`[data-keep-${name}]`);
    const video = () => document.querySelector('[data-scan-any] [data-scan-view] video');
    const token = () => keep()?.querySelector('[data-keep-token] input[name="__RequestVerificationToken"]')?.value ?? '';
    const idIn = address => new URL(address, location.href).pathname.match(/^\/scan\/([0-9a-f]{32})$/)?.[1] ?? null;

    let catches = []; // { code | id, job, title, href, answer, thumb, row, phase }
    let open = null; // the product whose answer is shown
    let walk = null; // { id, last, prev, still, lastAt, full, queue, sending, leaving, foods, shown }
    let scout = null; // a walk that may begin: its stills wait on the phone until the first photo is recognised
    let lastPhoto = null; // the scan of the photo taken last, which the next one may be a further page of
    let sending = Promise.resolve(); // photos go out one after the other: each names the one before it
    let owner = null; // the element all of this belongs to; a new page starts anew

    const fresh = () => {
        if (owner === keep()) return;
        owner = keep();
        catches = [];
        open = null;
        walk = null;
        scout = null;
        lastPhoto = null;
        sending = Promise.resolve();
    };

    const send = async (address, fields, as = token()) => {
        if (!navigator.onLine) throw new Error('offline');
        const body = new FormData();
        body.append('__RequestVerificationToken', as);
        Object.entries(fields).forEach(([name, value]) => body.append(name, value));
        return fetch(address, { method: 'POST', body });
    };
    const offline = is => document.querySelector('[data-scan-any] [data-scan-offline]')?.toggleAttribute('hidden', !is);
    const wait = ms => new Promise(resolve => { setTimeout(resolve, ms); });
    const leave = href => window.Blazor.navigateTo(href);

    // ---- What is shown ------------------------------------------------------------------

    const rowOf = item => {
        if (!item.row) {
            item.row = part('row').content.firstElementChild.cloneNode(true);
            item.row.querySelector('button').addEventListener('click', () => {
                if (item.code) { open = item; show(); keep().scrollIntoView({ block: 'nearest' }); }
                else if (item.href) leave(item.href);
            });
        }
        const picture = item.row.querySelector('img');
        const icon = item.row.querySelector('.icon');
        picture.hidden = !item.thumb;
        icon.toggleAttribute('hidden', Boolean(item.thumb));
        if (item.thumb && picture.getAttribute('src') !== item.thumb) picture.src = item.thumb;
        item.row.querySelector('.scan-keep__name').textContent = item.title;
        item.row.querySelector('button').disabled = !item.code && !item.href;
        return item.row;
    };

    const show = () => {
        const box = keep();
        if (!box) return;
        const now = part('now');
        const rows = part('rows');
        const listed = catches.filter(c => c !== open).reverse();
        // An answer the person is reading or tapping in is not replaced by the same one.
        if (now.firstElementChild !== (open?.answer ?? null)) now.replaceChildren(...(open?.answer ? [open.answer] : []));
        now.hidden = !open?.answer;
        // Only what is new moves in: a row put in again would drop in again.
        const wanted = listed.map(rowOf);
        [...rows.children].filter(r => !wanted.includes(r)).forEach(r => r.remove());
        wanted.forEach((r, i) => { if (rows.children[i] !== r) rows.insertBefore(r, rows.children[i] ?? null); });
        rows.hidden = !listed.length;
        part('stock').hidden = !walk;
        box.hidden = !catches.length && !walk;
        // A deploy or a change elsewhere must not load the page anew under a running collection.
        box.toggleAttribute('data-live-hold', !box.hidden);
    };

    const drop = item => { catches = catches.filter(c => c !== item); };

    // ---- Barcodes -----------------------------------------------------------------------

    // The shopping list's scan sheet, whose answer is shown here (ProductScanSheet.razor).
    const answerIn = async response => {
        const page = new DOMParser().parseFromString(await response.text(), 'text/html');
        const sheet = page.querySelector('[data-scan-sheet]');
        const answer = sheet?.querySelector('.scan-answer');
        answer?.querySelector('[data-scan-next]')?.remove();
        return {
            waiting: Boolean(sheet?.querySelector('[data-autorefresh]')),
            loading: sheet?.querySelector('[data-autorefresh]'),
            answer: answer && document.importNode(answer, true),
        };
    };

    const follow = async (item, response) => {
        for (;;) {
            if (!response.ok) throw new Error(String(response.status));
            const address = response.url;
            const found = await answerIn(response);
            if (owner !== keep() || !catches.includes(item)) return;
            if (!found.waiting && !found.answer) {
                // Nothing to show here (number unknown, list busy): the sheet itself explains it.
                if (catches.length === 1 && !walk) leave(address);
                else { item.code = null; item.href = address; if (open === item) open = null; show(); }
                return;
            }
            item.answer = found.answer ?? document.importNode(found.loading, true);
            item.answer.removeAttribute('data-autorefresh');
            item.title = found.answer?.querySelector('h2, h3')?.textContent.trim() || item.title;
            show();
            if (found.answer) return;
            await wait(pollMs);
            response = await fetch(address);
        }
    };

    const takeCode = async code => {
        fresh();
        offline(false);
        if (walk) {
            enqueue(walk, 'codes', { code });
            return;
        }
        let item = catches.find(c => c.code === code);
        if (item) { open = item; show(); return; }
        item = { code, title: code, answer: null, scout };
        catches.push(item);
        open = item;
        try {
            await follow(item, await send(part('token').action, { code }));
        } catch {
            if (open === item) open = null;
            drop(item);
            show();
            offline(true);
        }
    };

    // Ticking off, putting away or adding to the list happens here, without leaving the picture.
    const stays = ['/shopping/tick-product', '/shopping/pantry/scan', '/shopping/own'];
    window.addEventListener('submit', async e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.closest('[data-keep-now]')) return;
        const item = open;
        const path = new URL(form.action).pathname;
        if (!item || !stays.includes(path)) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        const body = new FormData(form, e.submitter);
        body.set('__RequestVerificationToken', token());
        e.submitter?.setAttribute('aria-busy', 'true');
        try {
            let response = await fetch(path, { method: 'POST', body });
            if (path === '/shopping/own' && response.ok) response = await fetch(`/shopping?scan=${item.code}`);
            await follow(item, response);
        } catch {
            e.submitter?.removeAttribute('aria-busy');
            offline(true);
        }
    }, true);

    // js/pages/scanner.js read a barcode and asks whether it should send the form.
    document.addEventListener('dao:scan-code', e => {
        if (!keep()) return;
        e.preventDefault();
        void takeCode(e.detail);
    });

    // ---- Photos --------------------------------------------------------------------------

    const still = async () => {
        const source = video();
        if (!source?.videoWidth) return null;
        const scale = Math.min(1, maxSide / Math.max(source.videoWidth, source.videoHeight));
        const canvas = document.createElement('canvas');
        canvas.width = Math.round(source.videoWidth * scale);
        canvas.height = Math.round(source.videoHeight * scale);
        canvas.getContext('2d').drawImage(source, 0, 0, canvas.width, canvas.height);
        const blob = await new Promise(resolve => { canvas.toBlob(resolve, 'image/jpeg', 0.85); });
        if (!blob) return null;
        const small = document.createElement('canvas');
        small.width = small.height = 96;
        const side = Math.min(canvas.width, canvas.height);
        small.getContext('2d').drawImage(canvas, (canvas.width - side) / 2, (canvas.height - side) / 2, side, side, 0, 0, 96, 96);
        return { file: new File([blob], 'scan.jpg', { type: 'image/jpeg' }), thumb: small.toDataURL('image/jpeg', 0.7) };
    };

    const stateOf = async item => {
        const response = await fetch(`/scan/${item.id}/state${item.job ? `?job=${item.job}` : ''}`);
        if (!response.ok) throw new Error(String(response.status));
        return response.json();
    };

    const watch = async item => {
        const mine = item.watched = Symbol('watch');
        const current = () => owner === keep() && catches.includes(item) && item.watched === mine;
        while (current()) {
            let state;
            try { state = await stateOf(item); offline(false); } catch { offline(true); await wait(2 * pollMs); continue; }
            if (!current()) return;
            item.title = state.title;
            item.href = state.href;
            item.phase = state.phase;
            // The photo showed more than one thing: each has a row, and none opens by itself.
            if (state.things?.length && !item.among) {
                item.among = true;
                state.things.filter(other => !catches.some(c => c.id === other)).forEach(other => {
                    const further = { id: other, title: part('working').textContent, thumb: item.thumb, among: true };
                    catches.push(further);
                    void watch(further);
                });
            }
            if (state.phase === 'stock') {
                // Another walk is on the screen: this one keeps its row, which leads to its own check.
                if (walk) show(); else startWalk(item, state);
                return;
            }
            if (state.phase === 'joined') {
                // A further page: the first photo's row is read again with it.
                const id = idIn(state.href);
                const first = catches.find(c => c.id === id);
                if (walk?.id === id) {
                    walk.film.push({ thumb: item.thumb, state: 'sent' });
                    drop(item);
                    show();
                    tell(walk);
                    return;
                }
                if (first) { drop(item); first.among ||= item.among; first.href = null; first.job = null; void watch(first); show(); return; }
                item.id = id;
                item.job = null;
                continue;
            }
            if (state.phase === 'gone') { drop(item); show(); return; }
            if (state.phase !== 'working') endScout(item);
            if (state.phase === 'added') {
                // Certain and done: a message, no page.
                drop(item);
                show();
                window.dao.added?.(state.added, { id: item.id, thumb: item.thumb });
                return;
            }
            if (state.phase === 'ready' || state.phase === 'ask') {
                // Alone it opens by itself: one tap for one thing, as without an open camera.
                if (catches.length === 1 && !item.kept && !item.among && !walk) leave(state.href); else show();
                return;
            }
            show();
            await wait(pollMs);
        }
    };

    // The photo that might have begun a walk did not: its stills are of no use.
    const endScout = item => { if (item.scout && scout === item.scout) scout = null; };

    const takePhoto = async () => {
        fresh();
        const shot = await still();
        if (!shot) return;
        offline(false);
        if (walk) {
            if (hasRoom(walk)) { window.dao.filmFlash?.(video()); enqueue(walk, 'photos', { files: shot.file }, shot.thumb); }
            return;
        }
        const item = { id: null, title: part('working').textContent, thumb: shot.thumb };
        // Recognising takes a moment. In front of a fridge the person need not wait for it.
        if (!catches.length) {
            scout = item.scout = newWalk(null);
            void watchShelves(scout);
        }
        catches.push(item);
        open = null;
        show();
        const sent = sending.then(() => sendPhoto(item, shot.file));
        sending = sent;
        if (await sent) await watch(item);
    };

    // True when the photo has a scan of its own now that can be watched.
    const sendPhoto = async (item, file) => {
        if (owner !== keep() || !catches.includes(item)) return false;
        // The photo before it turned out to be a shelf while this one waited.
        if (walk) {
            drop(item);
            show();
            enqueue(walk, 'photos', { files: file }, item.thumb);
            return false;
        }
        try {
            const response = await send('/scan', { after: lastPhoto ?? keep().dataset.after ?? '', files: file });
            if (owner !== keep()) return false;
            const id = idIn(response.url);
            if (id) {
                item.id = lastPhoto = id;
                item.job = new URL(response.url).searchParams.get('job');
                return true;
            }
            if (!walk) { leave(response.url); return false; }
            walk.film.push({ thumb: item.thumb, state: 'refused' });
            tell(walk);
        } catch {
            endScout(item);
            offline(true);
        }
        drop(item);
        show();
        return false;
    };

    // Taken back: perhaps it was something else, so the photo asks what it is.
    document.addEventListener('dao:added-undone', e => {
        if (!keep() || walk) return;
        const { id, thumb } = e.detail;
        catches.push({ id, thumb, title: part('working').dataset.ask, href: `/scan/${id}?choose=1` });
        show();
    });

    // Ahead of js/pages/scan-any.js, which would send the picture as a form and leave the page.
    window.addEventListener('click', e => {
        if (!(e.target instanceof Element) || !e.target.closest('[data-scan-shutter]') || !keep()) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        // No further still fits: the round button now shows a tick and leads to the check.
        if (walk?.full) part('check').click();
        else void takePhoto();
    }, true);

    // ---- Walking along the shelves -------------------------------------------------------

    const lookMs = 350;
    const minGapMs = 1500;
    const [grayW, grayH] = [32, 24];
    const quiet = 5; // mean difference between two looks (0 to 255) below which the picture is sharp enough
    const isNew = 20; // and from the last still, above which it shows another shelf
    const tooDark = 28;
    const maxHeld = 8; // stills kept on the phone while it is not known yet that this is a walk
    const look = document.createElement('canvas');
    look.width = grayW;
    look.height = grayH;

    const count = state => {
        if (!walk) return;
        if (state.phase !== 'stock') { endWalk(walk); return; }
        walk.full = state.full;
        walk.foods = state.foods;
        window.dao.filmRead?.(walk.film, state.unread);
        const check = part('check');
        const word = part('word');
        check.href = state.href;
        walk.asks = state.asks;
        showCount(walk);
        check.toggleAttribute('data-asks', state.asks > 0);
        word.textContent = state.asks > 0 ? word.dataset.ask : word.dataset.done;
        part('film').dataset.check = word.textContent;
        say(walk, state.added);
        tell(walk);
        void drip(walk);
    };

    // Beside "Prüfen" stands what is to be answered, beside "Fertig" what was seen.
    const showCount = mine => { part('count').textContent = String(mine.asks > 0 ? mine.asks : mine.shown.size); };

    // What is certain is at home already: one message, which grows with the walk.
    const say = (mine, added) => {
        const said = added && `${added.entry} ${added.count}`;
        if (added && said !== mine.said) window.dao.added?.(added);
        mine.said = said;
    };

    const tell = mine => {
        if (walk !== mine || owner !== keep()) return;
        const tip = part('tip');
        tip.textContent = mine.offline ? tip.dataset.offline : mine.leaving ? tip.dataset.sending : mine.full ? tip.dataset.full : tip.dataset.walk;
        part('check').toggleAttribute('aria-busy', mine.leaving);
        window.dao.showFilm?.(mine.film, mine);
    };

    // An answer names a whole shelf; its foods arrive one after the other, as they were found.
    const drip = async mine => {
        if (mine.dripping) return;
        mine.dripping = true;
        while (walk === mine && owner === keep() && mine.shown.size < mine.foods.length) {
            const next = mine.foods.find(f => !mine.shown.has(f));
            if (next === undefined) break;
            mine.shown.add(next);
            showCount(mine);
            const food = document.createElement('li');
            food.textContent = next;
            part('names').prepend(food);
            await wait(150);
        }
        mine.dripping = false;
    };

    // Sending never holds up the walk: what is caught waits here and goes out in its order, again and
    // again while there is no connection. It goes on when another page of the app is opened meanwhile.
    const hasRoom = mine => !mine.full && (Boolean(mine.id) || mine.queue.length < maxHeld);
    const enqueue = (mine, path, fields, thumb) => {
        const frame = { thumb, state: 'waiting' };
        mine.film.push(frame);
        mine.queue.push({ path, fields, frame });
        tell(mine);
        void sendOn(mine);
    };
    const online = ms => new Promise(resolve => {
        const timer = setTimeout(resolve, ms);
        window.addEventListener('online', () => { clearTimeout(timer); resolve(); }, { once: true });
    });

    // On another tab or phone it was put away or sorted as something else: nothing more is taken, and
    // the scan's page shows what became of it.
    const endWalk = mine => {
        mine.queue.forEach(c => { c.frame.state = 'refused'; });
        mine.queue = [];
        mine.full = true;
        tell(mine);
        if (walk === mine && owner === keep()) leave(`/scan/${mine.id}`);
    };

    const sendOn = async mine => {
        if (mine.sending || !mine.id) return;
        mine.sending = true;
        for (let failed = 0; mine.queue.length;) {
            const { path, fields, frame } = mine.queue[0];
            try {
                const response = await send(`/scan/${mine.id}/${path}`, fields, mine.token);
                if (response.status >= 500 || response.status === 429) throw new Error(String(response.status));
                // Refused for good: sending it again changes nothing.
                mine.queue.shift();
                frame.state = !response.ok ? 'refused' : path === 'codes' ? 'read' : 'sent';
                failed = 0;
                mine.offline = false;
                if (!response.ok) { tell(mine); continue; }
                const state = await response.json();
                if (state.refused) frame.state = 'refused';
                if (state.phase !== 'stock') { endWalk(mine); break; }
                if (state.full) {
                    mine.queue.filter(c => c.path === 'photos').forEach(c => { c.frame.state = 'refused'; });
                    mine.queue = mine.queue.filter(c => c.path !== 'photos');
                }
                if (walk === mine) count(state);
            } catch {
                mine.offline = true;
                tell(mine);
                await online(Math.min(1000 * 2 ** failed++, 10000));
            }
        }
        mine.sending = false;
        if (mine.leaving && walk === mine && owner === keep()) leave(`/scan/${mine.id}`);
    };

    // The check shows what arrived, so it waits for what is still on its way.
    window.addEventListener('click', e => {
        if (!(e.target instanceof Element) || !e.target.closest('[data-keep-check]') || !walk?.queue.length) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        walk.leaving = true;
        tell(walk);
    }, true);

    // Brightness taken out, so a cloud or the fridge's lamp is no new shelf.
    const grayNow = () => {
        const source = video();
        if (!source?.videoWidth || source.paused || window.dao.scanPaused) return null;
        const context = look.getContext('2d', { willReadFrequently: true });
        context.drawImage(source, 0, 0, grayW, grayH);
        const { data } = context.getImageData(0, 0, grayW, grayH);
        const gray = Float32Array.from({ length: grayW * grayH }, (_, i) => (data[4 * i] + data[4 * i + 1] + data[4 * i + 2]) / 3);
        const mean = gray.reduce((sum, v) => sum + v, 0) / gray.length;
        return { mean, gray: gray.map(v => v - mean) };
    };
    const difference = (a, b) => a.reduce((sum, v, i) => sum + Math.abs(v - b[i]), 0) / a.length;

    const watchShelves = async mine => {
        const here = () => (walk === mine || scout === mine) && owner === keep();
        for (let round = 0; here(); round++) {
            await wait(lookMs);
            if (!here()) return;
            const now = grayNow();
            if (now) {
                mine.still = mine.prev && difference(mine.prev, now.gray) < quiet ? mine.still + 1 : 0;
                mine.prev = now.gray;
                if (!mine.goesOn) mine.last ??= now.gray; // the photo that began the walk
                if (mine.still >= 2 && now.mean > tooDark && hasRoom(mine) && !mine.leaving
                    && performance.now() - mine.lastAt > minGapMs && (!mine.last || difference(mine.last, now.gray) > isNew)) {
                    mine.last = now.gray;
                    mine.lastAt = performance.now();
                    const shot = await still();
                    if (shot && here()) {
                        window.dao.filmFlash?.(video());
                        enqueue(mine, 'photos', { files: shot.file }, shot.thumb);
                    }
                }
            }
            if (round % 6 === 5 && walk === mine && here()) {
                const state = await stateOf(mine).catch(() => null);
                if (state && here() && !mine.queue.length) count(state);
            }
        }
    };

    const newWalk = id => ({ id, last: null, prev: null, still: 0, lastAt: performance.now(), full: false,
        queue: [], sending: false, leaving: false, token: token(), foods: [], shown: new Set(), film: [] });

    const startWalk = (item, state) => {
        walk = scout ?? newWalk(item.id);
        const begun = walk === scout;
        scout = null;
        walk.id = item.id;
        // What went home before the walk was left has had its message.
        if (item.kept && state.added) walk.said = `${state.added.entry} ${state.added.count}`;
        walk.goesOn = Boolean(item.kept); // nothing was photographed yet: the first shelf counts as new
        if (item.thumb) walk.film.unshift({ thumb: item.thumb, state: 'sent' });
        open = null;
        drop(item);
        // Read while the first photo was still being recognised: they belong to the walk.
        const early = begun ? catches.filter(c => c.code && c.scout === walk) : [];
        early.forEach(c => { drop(c); enqueue(walk, 'codes', { code: c.code }); });
        show();
        count(state);
        offline(false);
        if (begun) void sendOn(walk); else void watchShelves(walk);
    };

    // ---- Going on with something from before ("Weitere Seite", "Weiter aufnehmen") --------

    const goOn = async () => {
        fresh();
        const id = keep()?.dataset.after;
        if (!id || catches.length || walk) return;
        const item = { id, job: null, title: '', kept: true };
        const state = await stateOf(item).catch(() => null);
        if (state?.phase !== 'stock' || owner !== keep() || catches.length || walk) return;
        startWalk(item, state);
    };
    window.Blazor?.addEventListener('enhancedload', goOn);
    void goOn();
})();
