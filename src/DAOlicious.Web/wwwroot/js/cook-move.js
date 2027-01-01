// Going on with a cooking on another device (docs/features/cooking-on-another-device.md), on top of js/cooking.js:
//  - the device that cooks says where the cook is: the step, the recipe's timers and ticks;
//  - a tap on the offer moves all of it here; the page that opens takes the timers over;
//  - the device before keeps ringing until the new one has the timers. Then it puts them away, and
//    looks after them still: one that nobody has rung for after a while rings here.
// Nothing is posted before the first turned step or timer, so opening the page is not yet cooking.
(() => {
    const path = '/cook-now';
    const mineKey = 'dao-cook-now'; // { recipe id: { id, fields } }: what this device cooks
    const awayKey = 'dao-cook-away'; // [{ cooking, timer, heard, next }]: timers that ring on another device, or rang here after all
    const patienceMs = 15_000;
    const againMs = 30_000;
    const lineMs = 3_000;
    const answerMs = 2_000;
    // "Fertig" is a link, or sends the form that asks how it was; Enter in that form clicks its first button.
    const endings = '.cook-step__nav a:not([data-cook-go]), .cook__bar [data-swipe-close], [type="submit"][form="cook-finish"], form[data-cook-finish] [type="submit"]';
    const $ = (sel, root = document) => root.querySelector(sel);
    const read = (key, empty) => { try { return JSON.parse(localStorage.getItem(key)) ?? empty; } catch { return empty; } };
    const write = (key, value) => {
        try {
            if (Object.keys(value).length) localStorage.setItem(key, JSON.stringify(value));
            else localStorage.removeItem(key);
        } catch { /* storage blocked: the cooking stays on this device */ }
    };
    const mine = () => read(mineKey, {});
    const away = () => read(awayKey, []);
    const setMine = (recipe, value) => {
        const all = mine();
        if (value) all[recipe] = value; else delete all[recipe];
        write(mineKey, all);
    };

    const pageNow = () => $('[data-cook-now]');
    const token = () => $('input[name="__RequestVerificationToken"]')?.value;
    const checksKey = recipe => `dao-cook-checks:${recipe}`;
    const timersOf = recipe => {
        const own = `/recipe/${encodeURIComponent(recipe)}`;
        return window.daoCook.timers().filter(t => t.url === own || ['/', '?', '#'].some(c => t.url?.startsWith(own + c)));
    };
    const kind = () => {
        const touch = matchMedia('(pointer: coarse)').matches || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
        return !touch ? 'computer' : Math.min(screen.width, screen.height) >= 600 ? 'tablet' : 'phone';
    };

    // Asking and telling ------------------------------------------------------------------
    // Null when there is no answer in time: offline, or the machine is waking up.
    const send = async (to, fields) => {
        try {
            const body = fields && new FormData();
            for (const [name, value] of Object.entries(fields ?? {})) body.set(name, value);
            const answer = await fetch(to, {
                method: body ? 'POST' : 'GET', body, credentials: 'same-origin', cache: 'no-store', keepalive: Boolean(body),
                signal: AbortSignal.timeout(body ? 5 * answerMs : answerMs), headers: { accept: 'application/json' },
            });
            if (answer.status === 410) return { over: true };
            return answer.ok && !answer.redirected && answer.status === 200 ? await answer.json() : null;
        } catch {
            return null;
        }
    };

    let ready = null; // the page whose cooking was compared with the server
    let taking = false; // the server's timers are being written: no news to tell
    let owed = false; // a step was turned before the page was compared
    let adopted = ''; // the cooking whose place this page took over: a slow second answer must not turn the step back
    let over = false; // finished, together or with a tap here: nothing to go on with until a step is turned
    let overAt = '';
    let telling = 0;
    let retry = 0;
    const tell = () => { clearTimeout(telling); telling = setTimeout(tellNow, 300); };
    // One after the other: two first words at once would begin two cookings.
    let busy = false;
    let again = false;
    const tellNow = async () => {
        if (busy) { again = true; return; }
        busy = true;
        clearTimeout(retry);
        try { await tellAll(); } finally { busy = false; }
        if (again) { again = false; tellNow(); }
    };
    const tellAll = async () => {
        const known = mine();
        const page = pageNow();
        const recipes = new Set(Object.keys(known).filter(recipe => !known[recipe].gone));
        const here = page?.dataset.cookNow;
        if (here && ready === page && !over && !known[here]?.gone && (window.daoCook.current() > 0 || timersOf(here).length)) recipes.add(here);
        else if (here && ready !== page) owed = true;
        for (const recipe of recipes) {
            const onPage = recipe === here;
            if (onPage && ready !== page) { owed = true; continue; }
            const fields = onPage ? place(page) : known[recipe].fields;
            // The page was left with a timer running, and that one is over now.
            if (!onPage && known[recipe].left && !timersOf(recipe).some(t => !t.rung)) { end(recipe); continue; }
            const timers = JSON.stringify(timersOf(recipe).map(({ id, label, start, end: until, rung, url }) => ({ id, label, start, end: until, rung, url })));
            // Only news: saying the same again would keep a recipe nobody cooks any more.
            if (!onPage && known[recipe].sent === timers) continue;
            done.delete(recipe);
            const state = await send(path, {
                ...fields, __RequestVerificationToken: token() ?? '', id: known[recipe]?.id ?? '', kind: kind(),
                timers,
                checks: sessionStorage.getItem(checksKey(recipe)) ?? '[]',
            });
            posted++;
            if (!state) { retry = setTimeout(tellNow, 10_000); continue; }
            const now = mine()[recipe];
            if (done.delete(recipe)) { finish(state.id); continue; } // left while the first word was on its way
            if (state.over) { setMine(recipe, null); if (onPage && ready === page) tell(); continue; } // forgotten for long: begun anew
            if (known[recipe] && !now) continue; // ended meanwhile
            if (state.here && !state.held) { compare(); continue; } // it moved here, and this page has not heard yet
            if (state.here) {
                // A step turned meanwhile is still to be told.
                const newer = now?.fields && known[recipe] && [fields, known[recipe].fields].every(old => JSON.stringify(now.fields) !== JSON.stringify(old));
                setMine(recipe, { ...now, id: state.id, fields: newer ? now.fields : fields, sent: newer ? undefined : timers });
                // The card here was drawn before this step arrived and leads to the one before.
                if (!onPage && !known[recipe].sent && $('[data-cook-offer] a.cook-move__go')) window.dao.refresh?.();
            } else lost(recipe, state);
        }
    };
    const place = page => {
        const { __RequestVerificationToken: _, ...fields } = Object.fromEntries([...page.querySelectorAll('input')].map(i => [i.name, i.value]));
        const step = window.daoCook.currentStep();
        return { ...fields, screen: window.daoCook.current(), step: step?.dataset.recipeStep ?? 0 };
    };

    // Moving --------------------------------------------------------------------------------
    // Another device has this recipe now; its timers stay here until that one holds them.
    const lost = (recipe, state) => {
        adopted = '';
        if (state.held) {
            const gone = timersOf(recipe);
            write(awayKey, [...away().filter(a => a.cooking !== state.id), ...gone.map(timer => ({ cooking: state.id, timer }))]);
            window.daoCook.replaceTimers(gone, []);
            setMine(recipe, null);
        } else {
            setMine(recipe, { ...mine()[recipe], id: state.id, gone: true });
        }
        if (pageNow()?.dataset.cookNow === recipe) refresh();
    };
    const refresh = to => window.Blazor?.navigateTo(to ?? location.pathname + location.search, { replaceHistoryEntry: true });

    // This device took it over: timers, ticks, and the step when the text is cut differently here.
    const adopt = state => {
        const kept = new Map(away().filter(a => a.cooking === state.id).map(a => [a.timer.id, a]));
        const rang = t => t.rung || Boolean(kept.get(t.id)?.heard && kept.get(t.id).timer.end >= t.end);
        write(awayKey, away().filter(a => a.cooking !== state.id));
        taking = true;
        // This device's own timers of the recipe stay beside them. One that rings in this phone's Clock app still does.
        window.daoCook.replaceTimers([], state.place.timers.map(t => ({ ...t, rung: rang(t), clock: kept.get(t.id)?.timer.clock ?? false })));
        // Turned on already while the answer was on its way: that step stays, and the ticks add up.
        const ticks = owed ? [...new Set([...state.place.checks, ...JSON.parse(sessionStorage.getItem(checksKey(state.recipeId)) ?? '[]')])] : state.place.checks;
        try { sessionStorage.setItem(checksKey(state.recipeId), JSON.stringify(ticks)); } catch { /* the ticks stay behind */ }
        document.dispatchEvent(new CustomEvent('dao-checks-changed'));
        taking = false;
        adopted = state.id;
        if (owed) return;
        const { step, screen: at } = state.place;
        const all = [...document.querySelectorAll('[data-step]')];
        const same = n => Number(all[n]?.dataset.recipeStep ?? 0) === step;
        const to = same(at) ? at : all.findIndex((_, n) => same(n));
        if (to >= 0 && to !== window.daoCook.current()) window.daoCook.show(to);
    };

    let refreshed = '';
    let waiting = 0;
    let unanswered = 0; // in a row: a device that is signed out is never answered, so it asks less and less
    let posted = 0; // answers to this device's own posts
    const compare = async () => {
        const page = pageNow();
        const before = posted;
        const list = await send(path);
        // Asked before the own post was through, so it is older than what this page knows. The very
        // first post even gives the device its name: without it the own cooking looks like another one's.
        if (list && before !== posted) return compare();
        if (!list) {
            // It moved here, but its timers have not arrived: nothing to say before they have.
            const arriving = page && page === pageNow() && ready !== page && 'cookArriving' in page.dataset;
            // Or it moved away and this device missed it: both would cook on, and ring.
            if (navigator.onLine && (arriving || (Object.keys(mine()).length && document.visibilityState === 'visible'))) {
                clearTimeout(waiting);
                waiting = setTimeout(compare, Math.min(lineMs * 2 ** Math.max(0, unanswered++ - 3), 60_000));
            }
            if (arriving) return false;
            // Offline: go on here, the server compares with the first word that gets through.
            if (page && page === pageNow()) ready = page;
            if (owed) tell();
            owed = false;
            return false;
        }
        unanswered = 0;
        const recipe = page?.dataset.cookNow;
        write(awayKey, away().filter(a => !a.heard || list.some(s => s.id === a.cooking)));
        for (const [id, own] of Object.entries(mine())) {
            const state = list.find(s => s.id === own.id);
            if (!state) setMine(id, null); // over; what still runs stays
            else if (!state.here && (state.held || !own.gone)) lost(id, state);
            else if (state.here && own.gone) setMine(id, { ...own, gone: undefined }); // back before the other one held it
        }
        if (page && page === pageNow()) {
            const here = list.find(s => s.here && s.recipeId === recipe);
            if (here) {
                if (!here.held && adopted !== here.id) adopt(here);
                // What was told last stays known: telling it again later would make this the newest cooking.
                const own = mine()[recipe];
                setMine(recipe, { id: here.id, fields: place(page), sent: own?.id === here.id ? own.sent : undefined });
            }
            ready = page;
            if (owed || (here && !here.held)) { owed = false; tellNow(); }
            // Not begun here, and meanwhile somebody began elsewhere or is done: the offer comes or goes.
            const other = here || window.daoCook.current() > 0 ? null : list.find(s => s.recipeId === recipe)?.id ?? '';
            if (other !== null && Boolean(other) !== Boolean($('[data-cook-offer]')) && refreshed !== `${recipe}/${other}` && !$(':popover-open, dialog[open]')) {
                refreshed = `${recipe}/${other}`;
                refresh();
            }
        }
        return list;
    };

    // Done: with a timer still running the cooking goes on until that is over.
    const done = new Set(); // left before the server gave the cooking its id
    const finish = id => send(`${path}/end`, { __RequestVerificationToken: token() ?? '', id });
    const end = recipe => {
        const own = mine()[recipe];
        if (pageNow()?.dataset.cookNow === recipe) ready = null; // a last step turned just before is no news any more
        if (!own) done.add(recipe);
        if (!own || own.gone) return;
        if (timersOf(recipe).some(t => !t.rung)) { setMine(recipe, { ...own, left: true }); return; }
        setMine(recipe, null);
        // A form that stores the cooking keeps this page open for a moment: a word from it would begin the cooking anew.
        if (pageNow()?.dataset.cookNow === recipe) { over = true; overAt = recipe; }
        finish(own.id);
    };

    // Timers ----------------------------------------------------------------------------------
    // Asked by js/cooking.js before it rings: a cooking that moved while this device slept takes its timers along.
    const ringing = async () => {
        if (Object.keys(mine()).length) await compare();
        return new Set();
    };
    // One that is over on the other device, but was not heard there (asleep, closed, no sound allowed).
    let watching = false;
    const lookAfter = async () => {
        // One that rang here is asked about again, less often: the other device may give it a minute more.
        const due = away().filter(a => Date.now() > (a.heard ? a.next ?? 0 : a.timer.end + patienceMs));
        if (!due.length || watching) return;
        watching = true;
        const list = await send(path);
        const back = [];
        const longer = [];
        const left = [];
        for (const item of away()) {
            if (!due.some(d => d.timer.id === item.timer.id)) { left.push(item); continue; }
            const state = list?.find(s => s.id === item.cooking);
            const there = state?.place.timers.find(t => t.id === item.timer.id);
            const own = item.heard && window.daoCook.timers().find(t => t.id === item.timer.id);
            if (own && there && own.end >= there.end) { // given more time here as well: that one stays
                left.push({ ...item, next: Date.now() + againMs });
            } else if (there && there.end > item.timer.end) { // a minute more
                if (item.heard) longer.push(item.timer);
                left.push({ cooking: item.cooking, timer: { ...item.timer, end: there.end } });
            } else if (item.heard) {
                if (!list || state) left.push({ ...item, next: Date.now() + againMs });
            } else if (!list || (there && !there.rung)) { back.push(item.timer); left.push({ ...item, heard: true, next: Date.now() + againMs }); }
        }
        write(awayKey, left);
        if (back.length || longer.length) window.daoCook.replaceTimers(longer, back);
        watching = false;
    };
    setInterval(lookAfter, 5000);

    // The card leaves ----------------------------------------------------------------------------
    // The refreshed page comes without it, so a copy closes the gap in its place.
    let card = null; // { path, copy, parent, before }: the card the page showed last
    const seeOff = () => {
        const last = card;
        const now = $('.cook-move:not(.cook-move--large, .is-leaving)');
        card = now && { path: location.pathname, copy: now.cloneNode(true), height: now.offsetHeight, parent: now.parentElement, before: now.previousElementSibling };
        if (!last || now || last.path !== location.pathname || !last.parent.isConnected) return;
        const { copy, parent, before } = last;
        copy.classList.add('is-leaving');
        copy.inert = true;
        for (const el of [copy, ...copy.querySelectorAll('*')]) for (const name of el.getAttributeNames()) if (/^(data-|id$|name$)/.test(name)) el.removeAttribute(name);
        copy.style.setProperty('--card-height', `${last.height}px`);
        if (before?.parentElement === parent) before.after(copy); else parent.prepend(copy);
        // A card that arrives meanwhile may have been patched into the copy: that one stays.
        Promise.allSettled(copy.getAnimations().map(a => a.finished)).then(() => { if (copy.matches('.is-leaving')) copy.remove(); });
    };

    // Wiring ------------------------------------------------------------------------------------
    let was = null; // the recipe another device had while this page stood by
    const init = () => {
        seeOff();
        const standby = $('[data-cook-away]')?.dataset.cookAway ?? null;
        const page = pageNow();
        const before = was;
        was = standby;
        // Every time: a page patched in place keeps its elements, whatever it shows now.
        ready = null;
        owed = false;
        adopted = '';
        if (page?.dataset.cookNow !== overAt) over = false;
        clearTimeout(waiting);
        if (page) {
            compare().then(list => {
                // The other device is done: this one has nothing to go on with.
                if (list && before && before === page.dataset.cookNow && !mine()[before]) refresh(`/recipe/${encodeURIComponent(before)}`);
            });
        } else if (Object.keys(mine()).length) {
            compare();
            if (Object.values(mine()).some(own => !own.gone && !own.sent)) tell(); // left before it got through
        }
    };
    // Kept until the server has it, also when the page is left on a bad line.
    const note = () => {
        const page = pageNow();
        const recipe = page?.dataset.cookNow;
        const own = mine()[recipe];
        if (own && !own.gone && ready === page) setMine(recipe, { ...own, fields: place(page), sent: undefined });
        tell();
    };
    document.addEventListener('dao-cook-step', () => { over = false; note(); });
    for (const type of ['dao-timers-changed', 'dao-checks-changed']) document.addEventListener(type, () => { if (!taking) note(); });
    document.addEventListener('dao-household', () => { if (pageNow() || Object.keys(mine()).length) compare(); });
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState !== 'visible') return;
        if (pageNow() || Object.keys(mine()).length) compare();
        lookAfter();
    });
    window.addEventListener('online', () => { if (Object.keys(mine()).length) tell(); });
    document.addEventListener('click', e => {
        const offer = e.target.closest?.('[data-cook-take]');
        if (offer) { card = null; $('[data-cook-kind]', offer.form).value = kind(); return; }
        const page = pageNow();
        if (page && e.target.closest?.(endings)) end(page.dataset.cookNow);
    }, true);

    window.daoCookMove = {
        finished: recipe => { over = true; overAt = recipe; },
        ringing, cooking: () => Object.keys(mine()).length > 0, open: () => pageNow() !== null,
    };

    // After js/cooking.js, which comes later in the bundle.
    const initLast = () => queueMicrotask(init);
    window.addEventListener('pageshow', initLast);
    window.Blazor?.addEventListener('enhancedload', initLast);
    initLast();
})();
