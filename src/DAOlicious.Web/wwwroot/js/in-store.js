// Opening the app in a shop (docs/features/in-store.md): when it is opened while the phone is at one
// of the household's markets, the shopping list comes up by itself, with that market chosen
// for the trip, so in its walking order.
//  - Only on a device that switched it on: that tap is where the system asks for the location.
//  - Only when the app is opened: a fresh start on the start page, or coming back to a tab after a
//    while. Never on a tap inside the app, a recipe, the cooking mode or a page opened by a link.
//  - Whoever touches the screen before the position is there wants something else: it does nothing.
//  - The position is compared here and goes nowhere; the server only hears the market.
// Texts and switches come from Components/UI/InStoreOffer.razor and SettingsPermissionsSheet.razor.
(() => {
    if (!window.Blazor || !navigator.geolocation) return;

    const key = 'dao-in-store'; // { on, places, at: { id, time }, left: { market id: times } }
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
            return fresh;
        } catch { return read().places ?? null; }
    };

    const arrived = async id => {
        const { token, freshToken } = window.dao.outbox;
        const post = antiforgery => fetch('/shopping/arrived', {
            method: 'POST', credentials: 'same-origin', signal: AbortSignal.timeout(4000),
            body: new URLSearchParams({ __RequestVerificationToken: antiforgery, id }),
        });
        try {
            let res = await post(token(document));
            if (res.status === 400) res = await post(await freshToken()); // the form key of a stored page
            return res.ok && !res.redirected;
        } catch { return false; } // no signal: the list opens as it was stored
    };

    let touched = 0;
    ['pointerdown', 'keydown', 'wheel'].forEach(type =>
        window.addEventListener(type, () => { touched++; }, { capture: true, passive: true }));

    let glance = null; // the list has just opened by itself: { id, until }
    const opened = async () => {
        const start = location.pathname;
        if (!read().on || !tabs.includes(start) || location.search || document.visibilityState !== 'visible') return;
        const before = touched;
        const stays = () => touched === before && location.pathname === start && document.visibilityState === 'visible'
            && !document.querySelector(':popover-open:not(.notice--client)');
        const known = await places();
        if (!known?.open || !known.markets.length || !stays()) return;
        let coords;
        try { coords = await position(); } catch (error) {
            // Refused: asking again at every start would be a nuisance.
            if (error?.code === 1) { keep({ on: false }); show(); }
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
        Blazor.navigateTo(list);
    };

    // A tick shows that it was right to open the list, leaving at once that it was not.
    window.addEventListener('submit', e => {
        if (!glance?.id || !e.target.matches?.('form[action="/shopping/tick"]')) return;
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
    const show = () => {
        const on = read().on === true;
        document.querySelectorAll('[data-in-store-offer]').forEach(el => { el.hidden = on; });
        document.querySelectorAll('[data-in-store-switch]').forEach(el => { el.checked = on; });
    };
    const switchOn = async el => {
        el.disabled = true;
        try {
            await position();
            keep({ on: true, left: {} });
            void places(); // kept for the first visit without a signal
        } catch (error) {
            // Allowed, but no position right now (a cellar): it counts as switched on.
            if (error?.code === 1) window.dao.showError(el.dataset.error, el.dataset.errorHint, el.matches('input') ? null : el);
            else keep({ on: true, left: {} });
        }
        el.disabled = false;
        show();
        return read().on === true;
    };

    document.addEventListener('click', async e => {
        const offer = e.target instanceof Element ? e.target.closest('[data-in-store-offer]') : null;
        if (!offer || !await switchOn(offer)) return;
        const card = offer.parentElement;
        card.querySelector('[data-in-store-text]').hidden = false;
        card.querySelector('[data-in-store-iphone]').hidden = !iphone;
    });
    document.addEventListener('change', e => {
        if (!(e.target instanceof Element) || !e.target.matches('[data-in-store-switch]')) return;
        if (e.target.checked) void switchOn(e.target);
        else keep({ on: false });
    });

    Blazor.addEventListener('enhancedload', () => { watchGlance(); show(); });
    show();

    let hiddenAt = null;
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'hidden') { hiddenAt = Date.now(); return; }
        const away = hiddenAt === null ? 0 : Date.now() - hiddenAt;
        hiddenAt = null;
        if (away >= awayMs) void opened();
    });
    // A reload, going back and a link from a page of the app are no opening.
    const entry = performance.getEntriesByType('navigation')[0];
    if (entry?.type === 'navigate' && location.pathname === '/' && !document.referrer.startsWith(location.origin)) {
        if (document.readyState === 'complete') void opened();
        else window.addEventListener('load', () => void opened(), { once: true });
    }
})();
