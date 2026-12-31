// Opening the app in a shop (docs/features/in-store.md): when it is opened while the phone is at one
// of the household's markets, the shopping list comes up by itself, with that market chosen
// for the trip, so in its walking order.
//  - Only on a device that said yes: asked once after the first ticks of a trip, or by the switch.
//    That tap is where the system asks for the location. Already allowed counts as yes.
//  - Only when the app is opened: a fresh start on the start page, or coming back to a tab after a
//    while. Never on a tap inside the app, a recipe, the cooking mode or a page opened by a link.
//  - Whoever touches the screen before the position is there wants something else: it does nothing.
//  - The position is compared here and goes nowhere; the server only hears the market.
// The question comes from Components/UI/InStoreAsk.razor, the switch from
// SettingsPermissionsSheet.razor.
(() => {
    if (!window.Blazor || !navigator.geolocation) return;

    const key = 'dao-in-store'; // { on, refused, asked, places, at: { id, time }, ticked, left: { market id: times } }
    const list = '/shopping';
    const tabs = ['/', '/recipes', '/week', list];
    const awayMs = 5 * 60 * 1000;
    const reachM = 75; // a map point lies somewhere in the building, the entrance and the shelves around it
    const roughM = 150; // a position less exact than this says nothing (precise location switched off)
    const visitMs = 3 * 60 * 60 * 1000;
    const glanceMs = 15000;
    const maxLeft = 3; // left again at once this often: somebody lives or works next door

    const read = () => {
        try { return JSON.parse(localStorage.getItem(key)) ?? {}; } catch { return {}; }
    };
    const keep = more => {
        try { localStorage.setItem(key, JSON.stringify({ ...read(), ...more })); return true; } catch { return false; }
    };

    const position = () => new Promise((resolve, reject) => {
        navigator.geolocation.getCurrentPosition(p => resolve(p.coords), reject,
            { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 });
    });

    // Fine for a few hundred metres; the shortest way over the globe is not needed here.
    const metres = (a, b) => {
        const rad = Math.PI / 180;
        const x = (b.lon - a.longitude) * rad * Math.cos(a.latitude * rad);
        return Math.hypot(x, (b.lat - a.latitude) * rad) * 6371000;
    };

    // The market the phone is at: { id }, { id: null } when two are too close to tell apart (the
    // list opens, the person picks), or null when it is at none.
    const marketAt = (coords, markets, trip) => {
        if (!(coords.accuracy <= roughM)) return null;
        const near = markets
            .map(m => ({ id: m.id, away: metres(coords, m) }))
            .filter(m => m.away <= reachM + Math.min(coords.accuracy, reachM))
            .sort((a, b) => a.away - b.away);
        if (near.length === 0) return null;
        const chosen = near.find(m => m.id === trip);
        if (chosen) return { id: chosen.id };
        return { id: near.length === 1 || near[1].away - near[0].away > coords.accuracy ? near[0].id : null };
    };

    // Shops often have no signal: then the markets of the last time have to do.
    const places = async () => {
        try {
            const res = await fetch('/shopping/places', { credentials: 'same-origin', signal: AbortSignal.timeout(4000) });
            if (res.redirected || !res.ok) return null; // signed out
            const fresh = await res.json();
            keep({ places: fresh });
            // Shut counts for now only: the kept copy may be read on another day.
            return { ...fresh, markets: fresh.markets.filter(m => !m.shut) };
        } catch { return read().places ?? null; }
    };

    // False too when others are shopping at the trip's market: then nothing is kept about it.
    const arrived = async id => {
        const { token, freshToken } = window.dao.outbox;
        const { ticked } = read();
        // How long ago this phone ticked, not when: its clock may differ from the server's.
        const own = ticked <= Date.now() ? { ticked: Math.round((Date.now() - ticked) / 1000) } : {};
        const post = antiforgery => fetch('/shopping/arrived', {
            method: 'POST', credentials: 'same-origin', signal: AbortSignal.timeout(4000),
            body: new URLSearchParams({ __RequestVerificationToken: antiforgery, id, ...own }),
        });
        try {
            let res = await post(token(document));
            if (res.status === 400) res = await post(await freshToken()); // the form key of a stored page
            return res.ok && !res.redirected;
        } catch { return false; } // no signal: the list opens as it was stored
    };

    let touched = 0;
    // It also ends an opening that a reload would carry on: the next page counts from 0 again.
    ['pointerdown', 'keydown', 'wheel'].forEach(type =>
        window.addEventListener(type, () => { touched++; flag(false); }, { capture: true, passive: true }));

    let glance = null; // the list has just opened by itself: { id, until }
    const opened = async () => {
        flag(true);
        try { await openHere(); } finally { if (!leaving) flag(false); }
    };
    // A page on its way out drops its requests, which ends the opening above:
    // the flag stays for the next page. `pagehide` alone can come after that.
    let leaving = false;
    ['beforeunload', 'pagehide'].forEach(type => window.addEventListener(type, () => { leaving = true; }));
    window.addEventListener('pageshow', () => { leaving = false; });
    // Since a deploy the app loads itself again (js/app.js), perhaps while the position is still
    // being looked for: that reload carries the opening on.
    const flagKey = 'dao-in-store-opening';
    const flagMs = 60000; // a flag left behind must not turn a much later reload by hand into an opening
    const flag = on => {
        try { if (on) sessionStorage.setItem(flagKey, Date.now()); else sessionStorage.removeItem(flagKey); } catch { /* no storage */ }
    };
    const flagged = () => { try { return Date.now() - sessionStorage.getItem(flagKey) < flagMs; } catch { return false; } };
    const openHere = async () => {
        const start = location.pathname;
        await allowed;
        if (!read().on || !tabs.includes(start) || location.search || document.visibilityState !== 'visible') return;
        const before = touched;
        const stays = () => touched === before && location.pathname === start && document.visibilityState === 'visible'
            && !document.querySelector(':popover-open:not(.notice--client)');
        const known = await places();
        if (!known?.open || !known.markets.length || !stays()) return;
        let coords;
        try { coords = await position(); } catch (error) {
            // Refused: asking again at every start would be a nuisance.
            if (error?.code === 1) { keep({ on: false, refused: true }); show(); }
            return;
        }
        const market = marketAt(coords, known.markets, known.trip);
        if (!market || !stays()) return;
        const { at, left = {} } = read();
        if (market.id && (left[market.id] ?? 0) >= maxLeft) return;
        // Changed by hand since the arrival, on the same visit: that choice stays.
        const sameVisit = at?.id === market.id && Date.now() - at.time < visitMs;
        const choose = market.id && market.id !== known.trip && !sameVisit;
        const there = market.id && (!choose || await arrived(market.id));
        if (there && !sameVisit) keep({ at: { id: market.id, time: Date.now() } });
        if (!stays()) return;
        if (start === list) { if (choose) window.dao.refresh(); return; }
        glance = { id: market.id, until: Date.now() + glanceMs };
        window.dao.moveTo(list);
    };

    // A tick shows that it was right to open the list, leaving at once that it was not.
    window.addEventListener('submit', e => {
        // Ended by hand, also a trip that was chosen by hand: not chosen again on this visit.
        if (e.target.matches?.('form[data-trip-end]')) keep({ at: { id: e.target.dataset.tripEnd, time: Date.now() } });
        // By tap or by scan: the server sees both and would take a tick kept nowhere for another person's.
        if (!e.target.matches?.('form[action="/shopping/tick"], form[action="/shopping/tick-product"]')) return;
        if (!e.target.querySelector('[aria-pressed="true"]')) { ticks++; keep({ ticked: Date.now() }); showAsk(); }
        if (!glance?.id) return;
        keep({ left: { ...read().left, [glance.id]: 0 } });
        glance = null;
    }, true);
    const watchGlance = () => {
        if (!glance || location.pathname === list) return;
        const { id, until } = glance;
        glance = null;
        if (id && Date.now() < until) keep({ left: { ...read().left, [id]: (read().left?.[id] ?? 0) + 1 } });
    };

    // Switching it on ------------------------------------------------------------------
    const iphone = /iPhone|iPad/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    // The question: from the second tick on, for this one visit. Seen counts as asked.
    let ticks = 0;
    const seen = new IntersectionObserver(entries => {
        if (entries.some(x => x.isIntersecting) && !read().asked) keep({ asked: Date.now() });
    });
    const showAsk = () => {
        const { on, asked } = read();
        const ask = on === undefined && ticks >= 2 && (!asked || Date.now() - asked < visitMs);
        document.querySelectorAll('[data-in-store-ask]').forEach(el => {
            el.hidden = !ask;
            if (ask) seen.observe(el);
        });
    };
    // Said yes in the shop: the market the phone is at is chosen at once, unless one is already.
    const markHere = async coords => {
        const known = await places();
        if (!coords || !known?.open || known.trip) return;
        const market = marketAt(coords, known.markets, null);
        if (!market?.id || !await arrived(market.id)) return;
        keep({ at: { id: market.id, time: Date.now() } });
        if (location.pathname === list) window.dao.refresh();
    };
    document.addEventListener('click', e => {
        const answer = e.target instanceof Element && e.target.closest('[data-in-store-yes], [data-in-store-no]');
        if (!answer) return;
        const yes = answer.matches('[data-in-store-yes]');
        keep({ on: yes, asked: Date.now() });
        show();
        if (!yes) return;
        // Turned down in the system's own question: off again without a word.
        position().then(markHere, error => {
            if (error?.code === 1) { keep({ on: false, refused: true }); show(); } else void places();
        });
    });

    const show = () => {
        showAsk();
        const on = read().on === true;
        document.querySelectorAll('[data-in-store-iphone]').forEach(el => { el.hidden = !iphone || on || !read().refused; });
        document.querySelectorAll('[data-in-store-switch]').forEach(el => { el.checked = on; });
    };
    const switchOn = async el => {
        el.disabled = true;
        try {
            await position();
            keep({ on: true, refused: false, left: {} });
            void places(); // kept for the first visit without a signal
        } catch (error) {
            // Allowed, but no position right now (a cellar): it counts as switched on.
            if (error?.code === 1) window.dao.showError(el.dataset.error, el.dataset.errorHint);
            else keep({ on: true, refused: false, left: {} });
        }
        el.disabled = false;
        show();
    };

    document.addEventListener('change', e => {
        if (!(e.target instanceof Element) || !e.target.matches('[data-in-store-switch]')) return;
        if (e.target.checked) void switchOn(e.target);
        else keep({ on: false });
    });

    Blazor.addEventListener('enhancedload', () => { watchGlance(); show(); });
    show();
    // Allowed on this device before (the markets page asks too): on, unless it was switched off here.
    const allowed = (async () => {
        try {
            const { state } = await navigator.permissions.query({ name: 'geolocation' });
            if (state === 'granted' && read().on === undefined) { keep({ on: true }); show(); }
        } catch { /* no such question here: the person is asked */ }
    })();

    let hiddenAt = null;
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'hidden') { hiddenAt = Date.now(); return; }
        const away = hiddenAt === null ? 0 : Date.now() - hiddenAt;
        hiddenAt = null;
        if (away >= awayMs) void opened();
    });
    // A reload by hand, going back and a link from a page of the app are no opening.
    const entry = performance.getEntriesByType('navigation')[0];
    const start = entry?.type === 'navigate' && !document.referrer.startsWith(location.origin);
    if ((start || (entry?.type === 'reload' && flagged())) && location.pathname === '/') {
        if (document.readyState === 'complete') void opened();
        else window.addEventListener('load', () => void opened(), { once: true });
    }
})();
