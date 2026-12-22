// DAOlicious service worker: offline reading and the offline shopping list (ADR 0017).
//
// - Pages worth keeping (recipe list, recipes, shopping list, week plan, offline page) are fetched
//   from the network first and stored; without a connection the stored copy is shown,
//   with a slow connection (supermarket basement) after a few seconds as well.
// - A stored page that is still current opens at once, without waiting for the network, and is
//   fetched again behind it (ADR 0089 point 5, "Current pages" below).
// - Tab pages, visible recipes and a pressed link are fetched ahead ("Pages loaded ahead").
// - Static files (CSS, JS, fonts, icons, recipe photos) come from the cache and are
//   refreshed in the background; fingerprinted files never change and are not refreshed.
// - A page that was never stored falls back to /offline, which lists the stored recipes.
// - While the server restarts (a deploy swaps the single machine, about half a minute), the
//   proxy answers 502/503/504: pages and form posts are retried for up to RESTART_WAIT_MS
//   instead of failing, and open pages get a 'restarting' message (js/app.js shows
//   "Reconnecting…"). A post is only repeated after such an answer, which means it never
//   reached the app.
// - Nothing else is touched: /api, /ops, the Blazor circuit and other origins go
//   straight to the network. Ticking off the shopping list offline lives in js/offline.js.
// The device keeps its own copy only: sign-out clears it ('clear' message below).

const PAGES = 'dao-pages-v2'; // v2: page addresses went English (ADR 0082), old pages hold dead links
const ASSETS = 'dao-assets-v1';
const AHEAD = 'dao-ahead-v1'; // apart from PAGES: a guess never pushes out a page someone read
const META = 'dao-meta-v1';
const OFFLINE_URL = '/offline';
const INDEX_URL = '/offline/index.json'; // answered here, never by the server
const KNOWN_URL = '/offline/known.json'; // what survives the worker being stopped (Current pages)
const MAX_PAGES = 80;
const MAX_ASSETS = 200;
const MAX_AHEAD = 30;
// Tab icons: browsers may ask for them at any time, offline too, so they are stored on install.
const ICONS = ['/favicon.svg', '/favicon.png'];
const MAX_KEEP = 30;
const NETWORK_WAIT_MS = 6000;
const RESTART_WAIT_MS = 45000;
const RESTART_CODES = [502, 503, 504];

// Tabs and settings that only read household data. Without a query only: another day, person or
// "help for this page" would push the recipes out of the store.
const BARE_PAGES = ['/diary', '/profile', '/profile/groups', '/profile/areas', '/profile/language', '/help', '/news', '/roadmap'];
const keepUrl = url => keepPage(url.pathname) || (url.search === '' && BARE_PAGES.includes(url.pathname));
const keepPage = path => path === '/' || path === '/shopping' || path === '/shopping/pantry' || path === '/week' || path === '/eating-out' || path === '/eating-out/menu' || path === OFFLINE_URL || path.startsWith('/recipe/');
// The kitchen card (/eating-out) is pinned: restaurants often have no signal (ADR 0033). So is
// the menu page the eating-out tab opens on, so the tab still opens and the card stays one tap away.
const pinned = path => path === '/' || path === '/shopping' || path === '/eating-out' || path === '/eating-out/menu' || path === OFFLINE_URL;
const bypass = path => /^\/(_blazor|api|ops|healthz|share)(\/|$)/.test(path);
const isAsset = path => /^\/(_framework|_content|css|js|fonts|icons|recipe-images|recipes\/photo)\//.test(path)
    || /\.(css|js|woff2?|png|jpe?g|webp|gif|svg|ico|webmanifest)$/.test(path);
const fingerprinted = path => path.startsWith('/_framework/') || /\.[a-z0-9]{8,}\.(css|js|woff2|png|svg)$/.test(path);

// Cache key without the Blazor "enhanced navigation" accept header: a page is a page.
const pageKey = url => new Request(url.pathname + url.search);

self.addEventListener('install', event => {
    event.waitUntil(Promise.all([
        storePage(new URL(OFFLINE_URL, self.location.origin)).catch(() => { /* next visit */ }),
        caches.open(ASSETS).then(cache => cache.addAll(ICONS)).catch(() => { /* next visit */ }),
    ]));
    self.skipWaiting();
});

self.addEventListener('activate', event => {
    const current = [PAGES, AHEAD, ASSETS, META];
    event.waitUntil((async () => {
        for (const name of await caches.keys()) if (!current.includes(name)) await caches.delete(name);
        await self.clients.claim();
    })());
});

self.addEventListener('message', event => {
    const data = event.data ?? {};
    if (data.type === 'keep' && Array.isArray(data.links)) event.waitUntil(keep(data.links));
    if (data.type === 'title' && typeof data.path === 'string') event.waitUntil(remember(data.path, data.title));
    if (data.type === 'ahead' && Array.isArray(data.paths)) event.waitUntil(loadAhead(data.paths, data.press === true));
    if (data.type === 'clear') event.waitUntil(clearAll());
    if (data.type === 'shown' && typeof data.path === 'string') event.waitUntil(answerShown(event.source, data.path));
    if (data.type === 'stamp' && typeof data.stamp === 'string') event.waitUntil(hear(data.stamp, data.own === true));
});

// The daily reminder (ADR 0049, js/reminders.js): the server sends the today card's lines as an
// end-to-end encrypted push; shown as one notification that replaces yesterday's. Tapping it
// opens data.url through the handler below.
self.addEventListener('push', event => {
    let data = {};
    try { data = event.data?.json() ?? {}; } catch { data = { body: event.data?.text() ?? '' }; }
    event.waitUntil(self.registration.showNotification(String(data.title || 'DAOlicious'), {
        body: String(data.body ?? ''),
        tag: String(data.tag || 'dao-reminder'),
        icon: '/icons/icon-192.png',
        data: { url: String(data.url || '/') },
    }));
});

// A finished cooking timer (js/cooking.js): tapping its notification brings the person back
// to the step that started it (data.url, a same-origin path).
self.addEventListener('notificationclick', event => {
    event.notification.close();
    const path = String(event.notification.data?.url ?? '/');
    const target = new URL(path.startsWith('/') ? path : '/', self.location.origin);
    event.waitUntil((async () => {
        const open = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
        const same = open.find(c => new URL(c.url).pathname === target.pathname);
        if (same) return same.focus();
        if (open.length) {
            const client = await open[0].focus();
            return client.navigate?.(target.href) ?? client;
        }
        return self.clients.openWindow(target.href);
    })());
});

self.addEventListener('fetch', event => {
    const req = event.request;
    const url = new URL(req.url);
    if (url.origin !== self.location.origin) return;
    if (req.method === 'POST') {
        // Measurements and the app's API change nothing a page shows; sharing starts an import.
        if (bypass(url.pathname) && !url.pathname.startsWith('/share')) return;
        event.waitUntil(distrust());
        if (isFormPost(req, url)) event.respondWith(formPost(event, req, url));
        return;
    }
    if (req.method !== 'GET') return;
    if (url.pathname === INDEX_URL) { event.respondWith(readIndexResponse()); return; }
    if (bypass(url.pathname)) return;
    const html = req.mode === 'navigate' || (req.headers.get('accept') ?? '').includes('text/html');
    if (html) event.respondWith(page(event, req, url));
    else if (isAsset(url.pathname)) event.respondWith(asset(event, req, url));
});

// A plain form post from a page (a full submit or Blazor's enhanced form fetch). Uploads
// (multipart) are left alone: their body is large and they have a longer busy time.
const isFormPost = (req, url) => !bypass(url.pathname)
    && (req.headers.get('content-type') ?? '').startsWith('application/x-www-form-urlencoded');

// Pages whose stored copy is older than an instant tap the server has stored (js/instant.js).
const outdated = new Set();

const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

async function tell(type) {
    for (const client of await self.clients.matchAll({ type: 'window' })) client.postMessage({ type });
}

// fetch, but through a server restart: on 502/503/504 wait and try again (1 s, 2 s, then
// every 3 s) until RESTART_WAIT_MS have passed. Network errors (offline) are not retried.
async function throughRestart(req, state = {}) {
    const started = Date.now();
    const body = req.method === 'GET' ? undefined : await req.clone().arrayBuffer();
    for (let attempt = 0; ; attempt++) {
        const res = await fetch(body === undefined ? req : again(req, body));
        if (!RESTART_CODES.includes(res.status) || Date.now() - started > RESTART_WAIT_MS) {
            if (state.restarting) await tell('restarted');
            return res;
        }
        if (!state.restarting) {
            state.restarting = true;
            await tell('restarting');
        }
        await sleep(Math.min(1000 * (attempt + 1), 3000));
    }
}

// A copy of a post that can be sent again. A navigation's mode cannot be copied; the
// redirect mode is kept, so a full-page submit still gets its redirect as it expects.
const again = (req, body) => new Request(req.url, {
    method: req.method, headers: req.headers, body, credentials: req.credentials,
    redirect: req.redirect, referrer: req.referrer,
});

// Current pages (ADR 0089 point 5) ------------------------------------------------------
// The server marks every page with the household's data stamp and the device's look (its
// cookies). `known` is the newest of both this device has heard of; a stored page with the same
// two would come out the same, so it opens at once. It is fetched again behind that, and when
// the fresh copy differs the page on screen refreshes itself (js/app.js, "newer").
//  - since: copies asked for before this moment are not trusted. Every post moves it, because
//    a page may also show what the stamp does not cover (a running import).
//  - heard: when `known` was true on the server, so a slow old answer never replaces a newer one.
//  - follows: a page has said that it hears about changes; without that nothing opens at once.
const known = { stamp: null, look: null, since: 0, heard: 0, follows: false };
const RECENT_MS = 3000; // a copy this young needs no second look
const checks = new Map(); // address -> the fetch behind a page that opened at once

const ready = (async () => {
    try {
        const stored = await caches.open(META).then(c => c.match(KNOWN_URL)).then(res => res?.json());
        if (!stored) return;
        // A post that woke the worker has already moved `since`: then only `follows` is news.
        if (known.since === 0) Object.assign(known, stored); else known.follows = stored.follows;
    } catch { /* nothing stored: every page waits for the network once */ }
})();

let written = Promise.resolve();
const writeKnown = () => (written = written.then(async () => {
    const cache = await caches.open(META);
    await cache.put(KNOWN_URL, new Response(JSON.stringify(known), { headers: { 'content-type': 'application/json' } }));
}).catch(() => { /* storage full: known until the worker stops */ }));

function distrust() {
    known.stamp = null;
    known.since = known.heard = Date.now();
    return ready.then(writeKnown);
}

// What an answer says about the newest state; `at` is when that was true at the earliest.
function learn(res, at) {
    const stamp = res.headers.get('x-dao-stamp');
    if (!stamp || at < known.heard) return Promise.resolve();
    Object.assign(known, { stamp, look: res.headers.get('x-dao-look'), heard: at });
    return writeKnown();
}

// A stamp from a page: from the live stream, or from the answer to its own instant action. The
// stream cannot tell whether a post on its way is in its stamp, so it only replaces a known one.
async function hear(stamp, own) {
    await ready;
    if (stamp === known.stamp || (!own && known.stamp === null)) return;
    Object.assign(known, { stamp, heard: Date.now() });
    await writeKnown();
}

// Not the cooking mode and the edit forms: they never refresh themselves (data-live-hold), so an
// old copy would stay. Not the kitchen card: in full screen it holds a refresh back, and a waiter
// must not read a card without the newest allergy. A reload asks for the server's page.
const followsChanges = url => keepUrl(url) && !/^\/recipe\/[^/]+\/./.test(url.pathname) && url.pathname !== '/eating-out';
const opensAtOnce = (req, url) => followsChanges(url)
    && !(req.mode === 'navigate' && ['reload', 'no-cache'].includes(req.cache));

const askedAt = res => Number(res.headers.get('x-dao-asked') ?? 0);
const until = res => Number(res.headers.get('x-dao-until') ?? 0);
const isCurrent = res => known.follows && known.stamp !== null && !res.headers.has('x-dao-polls') && askedAt(res) >= known.since && Date.now() < until(res)
    && res.headers.get('x-dao-stamp') === known.stamp && res.headers.get('x-dao-look') === known.look;

async function currentCopy(url) {
    for (const name of [PAGES, AHEAD]) {
        const copy = await caches.open(name).then(c => c.match(pageKey(url)));
        if (copy && isCurrent(copy)) return copy;
    }
    return undefined;
}

// A full load of a copy from before a deploy names the script files of that time. Without them the
// page would be dead, so it only opens when they are still here; a tab change keeps its scripts.
async function hasFiles(res) {
    const cache = await caches.open(ASSETS);
    const files = JSON.parse(res.headers.get('x-dao-files') ?? '[]');
    const held = await Promise.all(files.map(file => cache.match(new URL(file, self.location.origin))));
    return held.every(Boolean);
}

// What a page shows, without what differs in every answer: the form key, fields that carry the
// time of the answer (js/app.js moves them on), Blazor's own markers, the script nonce and made-up ids.
const varies = /<input\b[^>]*\b(?:__RequestVerificationToken|data-now)\b[^>]*>|<!--[\s\S]*?-->|\bnonce="[^"]*"|\b[0-9a-f]{32}\b/g;
const shownBy = html => html.split(varies).join('');

// The fetch behind a page that opened at once: null when it was right, otherwise what is newer.
// With the same stamp the content decides: opening hours or the roadmap change without one.
async function check(url, shown) {
    const at = Date.now();
    let res;
    try {
        res = await fetch(pageKey(url), { credentials: 'same-origin', headers: { accept: 'text/html' } });
    } catch { return null; } // no connection: the copy stays
    if (res.redirected || [401, 403, 404].includes(res.status)) { // signed out, recipe gone
        await distrust();
        return { stamp: null };
    }
    if (!worthKeeping(res, url)) return null;
    await learn(res, at);
    const [stamp, look] = [res.headers.get('x-dao-stamp'), res.headers.get('x-dao-look')];
    const fresh = res.clone();
    await savePage(url, res, at);
    if (look !== shown.headers.get('x-dao-look')) return { stamp: null };
    if (stamp !== shown.headers.get('x-dao-stamp')) return { stamp };
    return shownBy(await fresh.text()) === shownBy(await shown.text()) ? null : { stamp: null };
}

// A page asks after it is on screen, so the answer never meets a page that is still loading.
async function answerShown(client, path) {
    await ready;
    if (!known.follows) {
        known.follows = true;
        await writeKnown();
    }
    const newer = await checks.get(path);
    if (newer) client?.postMessage({ type: 'newer', path, stamp: newer.stamp });
}

// Pages loaded ahead (js/ahead.js decides which) ------------------------------------------
const AHEAD_AT_ONCE = 2;
const ahead = new Map(); // address -> its fetch: the copy, or null when there is none to use
let waiting = [];
let lanes = 0;

// Only addresses whose GET changes nothing: a menu draft or a scan in the query stores something.
const loadsAhead = url => url.origin === self.location.origin && followsChanges(url)
    && (url.search === '' || url.pathname === '/' || url.pathname === '/week' || url.pathname.startsWith('/recipe/'));

async function loadAhead(paths, press) {
    const urls = paths.slice(0, MAX_AHEAD).map(path => new URL(String(path), self.location.origin)).filter(loadsAhead);
    if (press) { // the finger is on it: do not queue
        await Promise.all(urls.map(aheadCopy));
        return;
    }
    waiting = [...urls, ...waiting].slice(0, MAX_AHEAD); // the page on screen goes first
    const lane = async () => {
        lanes++;
        for (let url = waiting.shift(); url; url = waiting.shift()) await aheadCopy(url);
        lanes--;
    };
    const started = [];
    while (lanes < AHEAD_AT_ONCE && started.length < urls.length) started.push(lane());
    await Promise.all(started);
}

function aheadCopy(url) {
    const path = url.pathname + url.search;
    if (!ahead.has(path)) ahead.set(path, fetchAhead(url).catch(() => null).finally(() => ahead.delete(path)));
    return ahead.get(path);
}

// Marked as a prefetch like storePage; the check behind the opened copy counts as the reading.
async function fetchAhead(url) {
    await ready;
    const held = await currentCopy(url);
    if (held) return held;
    const at = Date.now();
    const res = await fetch(url.pathname + url.search, { credentials: 'same-origin', headers: { accept: 'text/html', purpose: 'prefetch' } });
    // Something was posted or the person signed out meanwhile: this may be the time before it.
    if (!worthKeeping(res, url) || at < known.since) return null;
    await learn(res, at);
    const copy = await storedCopy(res, at);
    // Follows a running job: the real view asks for itself, and may start what a prefetch must not.
    if (copy.headers.has('x-dao-polls')) return null;
    copy.headers.set('x-dao-ahead', '1');
    const pages = await caches.open(PAGES);
    const kept = await pages.match(pageKey(url)) !== undefined;
    const cache = kept ? pages : await caches.open(AHEAD);
    if (!await put(cache, pageKey(url), copy.clone())) return null;
    if (!kept) await trim(cache, MAX_AHEAD);
    return copy;
}

// Sign-out and the deletion of an account or household all post here; the server then empties the
// caches (Clear-Site-Data). A page asked for before that must not be put back afterwards.
const endsSignIn = url => url.pathname.startsWith('/account/');
let signedOutAt = 0;

async function formPost(event, req, url) {
    const res = await throughRestart(req);
    if (endsSignIn(url)) signedOutAt = Date.now();
    if (res.ok && req.headers.has('x-dao-instant') && req.referrer) outdated.add(new URL(req.referrer).pathname);
    // Pages asked for while it ran may show the time before it.
    event.waitUntil(distrust());
    event.waitUntil(learn(res, Date.now()));
    return res;
}

async function page(event, req, url) {
    const at = Date.now();
    await ready;
    const path = url.pathname + url.search;
    checks.delete(path);
    // A copy loaded ahead is always fetched again: that request counts as the reading and
    // moves the page into the store of read ones.
    const open = stored => {
        const guess = stored.headers.has('x-dao-ahead');
        if (guess || at - askedAt(stored) > RECENT_MS) {
            // Moved first, so the page counts as read offline even when the check fails.
            const moved = guess ? moveToRead(url).catch(() => { /* storage full */ }) : Promise.resolve();
            const shown = stored.clone();
            const behind = moved.then(() => check(url, shown));
            checks.set(path, behind);
            event.waitUntil(behind);
        }
        return stored;
    };
    const stored = opensAtOnce(req, url) ? await currentCopy(url) : undefined;
    if (stored && (req.mode !== 'navigate' || await hasFiles(stored))) return open(stored);

    const state = {};
    const ask = () => throughRestart(req, state).then(res => {
        // An address that only redirects did something first (chose the people, the language).
        const acted = res.redirected || res.type === 'opaqueredirect';
        if (acted) event.waitUntil(distrust());
        event.waitUntil(learn(res, acted ? Date.now() : at));
        if (worthKeeping(res, url)) event.waitUntil(savePage(url, res.clone(), at));
        return res;
    });
    // On its way already since the press: wait for that answer instead of asking twice. Even if
    // someone changed something meanwhile it is as new as the page could be; the check behind follows.
    const early = opensAtOnce(req, url) ? ahead.get(path) : undefined;
    const network = early ? early.then(copy => (copy && askedAt(copy) >= known.since ? open(copy.clone()) : ask())) : ask();
    const cached = keepUrl(url) ? await matchPage(url) : undefined;
    if (!cached) return network.catch(() => fallback(url));
    // A slow connection shows the stored copy after a few seconds; a restarting server is
    // waited for instead (the copy would hide that a tap did nothing). So is a re-render in place
    // after an instant tap: the page already shows more than the copy.
    const inPlace = () => outdated.has(url.pathname) && (req.headers.get('accept') ?? '').includes('blazor-enhanced-nav');
    const slow = new Promise(resolve => setTimeout(() => { if (!state.restarting && !inPlace()) resolve(cached); }, NETWORK_WAIT_MS));
    // A server error that outlasts the wait shows the stored copy as well.
    return Promise.race([network.then(res => (res.status >= 500 ? cached : res)), slow]).catch(() => cached);
}

async function moveToRead(url) {
    const [pages, guesses] = [await caches.open(PAGES), await caches.open(AHEAD)];
    const copy = await guesses.match(pageKey(url));
    if (!copy || !await put(pages, pageKey(url), copy)) return;
    await guesses.delete(pageKey(url));
    await trim(pages, MAX_PAGES, key => pinned(new URL(key.url).pathname), forget);
}

const worthKeeping = (res, url) => res.ok && !res.headers.has('x-dao-once') && res.type === 'basic' && !res.redirected && keepUrl(url)
    && (res.headers.get('content-type') ?? '').includes('text/html');

async function matchPage(url) {
    const cache = await caches.open(PAGES);
    // "/?filter=..." or another week offline: the list or week as last seen is better than nothing.
    const loose = url.pathname === '/' || url.pathname === '/week';
    const exact = await cache.match(pageKey(url)) ?? await caches.open(AHEAD).then(c => c.match(pageKey(url)));
    if (exact) return exact;
    // The kitchen card never matches loosely like the list: another person's card would
    // look the same in full screen. Only a stored card of the same person (or the same
    // "Today for" card) in another language stands in (ADR 0033).
    if (url.pathname === '/eating-out') return samePersonCard(cache, url);
    return loose ? cache.match(url.pathname, { ignoreSearch: true }) : undefined;
}

async function samePersonCard(cache, url) {
    const person = url.searchParams.get('person');
    for (const req of await cache.keys()) {
        const stored = new URL(req.url);
        if (stored.pathname === '/eating-out' && stored.searchParams.get('person') === person) return cache.match(req);
    }
    return undefined;
}

// The cooking mode of a recipe that was read but never cooked offline: the stored recipe.
async function fallback(url) {
    const recipe = url.pathname.match(/^(\/recipe\/[^/]+)\/cook$/)?.[1];
    const stored = recipe ? await matchPage(new URL(recipe + url.search, url)) : undefined;
    return stored ?? offlinePage();
}

async function offlinePage() {
    const cached = await caches.open(PAGES).then(c => c.match(OFFLINE_URL));
    return cached ?? new Response('<!DOCTYPE html><meta charset="utf-8"><title>Offline</title><p>Offline.</p>',
        { status: 503, headers: { 'content-type': 'text/html; charset=utf-8' } });
}

// Marked as a prefetch, so the server's usage counters do not take storing for reading.
async function storePage(url) {
    const at = Date.now();
    const res = await fetch(url.pathname + url.search, { credentials: 'same-origin', headers: { accept: 'text/html', purpose: 'prefetch' } });
    if (worthKeeping(res, url)) await savePage(url, res, at);
}

// Not when someone signed out since the page was asked for, or while it was written.
async function put(cache, key, copy) {
    if (askedAt(copy) <= signedOutAt) return false;
    await cache.delete(key); // re-insert: the most recent page is kept longest
    await cache.put(key, copy);
    if (askedAt(copy) > signedOutAt) return true;
    await cache.delete(key);
    return false;
}

async function savePage(url, res, at) {
    const cache = await caches.open(PAGES);
    const key = pageKey(url);
    const copy = await storedCopy(res, at);
    if (!await put(cache, key, copy)) return;
    outdated.delete(url.pathname);
    await caches.open(AHEAD).then(c => c.delete(key));
    await trim(cache, MAX_PAGES, key => pinned(new URL(key.url).pathname), forget);
}

// The copy notes when it was asked for, until when its stamp stands (the server says for how many
// seconds, so a wrong clock on the device does no harm) and its own CSS and JS files. Blazor only patches in an answer that carries its
// header, which the server sends to enhanced navigation alone; a copy from a full load without
// it would make the next tab change a full load again. A page that follows a running job asks
// again every few seconds (js/app.js, data-autorefresh) and must not meet its own old copy.
async function storedCopy(res, at) {
    const html = await res.text();
    const headers = new Headers(res.headers);
    headers.set('x-dao-asked', String(at));
    headers.set('blazor-enhanced-nav', 'allow');
    headers.delete('content-encoding'); // the body is already unpacked
    headers.delete('content-length');
    if (html.includes('data-autorefresh="')) headers.set('x-dao-polls', '1');
    headers.set('x-dao-until', String(at + 1000 * Number(headers.get('x-dao-stamp-seconds') ?? 0)));
    headers.set('x-dao-files', JSON.stringify([...html.matchAll(/<(?:script|link)\b[^>]*?\b(?:src|href)="([^"]+\.(?:css|js))"/g)].map(m => m[1])));
    return new Response(html, { status: res.status, statusText: res.statusText, headers });
}

async function asset(event, req, url) {
    const cache = await caches.open(ASSETS);
    const cached = await cache.match(req);
    const refresh = fetch(req).then(async res => {
        if (res.ok && res.type === 'basic') {
            await cache.put(req, res.clone());
            await trim(cache, MAX_ASSETS);
        }
        return res;
    });
    if (!cached) return refresh;
    if (!fingerprinted(url.pathname)) event.waitUntil(refresh.catch(() => { /* offline: keep the copy */ }));
    return cached;
}

// Pre-stores pages the person will likely want offline (favourites, recipes on the
// shopping list). Only pages that are missing; at most MAX_KEEP per call, one by one.
// Titles come from the page that links them (text, never parsed HTML).
async function keep(links) {
    const cache = await caches.open(PAGES);
    for (const { href, title } of links.slice(0, MAX_KEEP)) {
        const url = new URL(String(href), self.location.origin);
        if (url.origin !== self.location.origin || !keepPage(url.pathname)) continue;
        if (!await cache.match(pageKey(url))) {
            try { await storePage(url); } catch { return; } // connection gone: try again next time
        }
        if (!(url.pathname in await readIndex())) await remember(url.pathname, title);
    }
}

async function trim(cache, max, keepKey = () => false, onDelete = async () => {}) {
    const keys = (await cache.keys()).filter(k => !keepKey(k));
    for (const key of keys.slice(0, Math.max(0, keys.length - max))) {
        await cache.delete(key);
        await onDelete(new URL(key.url).pathname);
    }
}

async function readIndex() {
    const res = await caches.open(META).then(c => c.match(INDEX_URL));
    try { return res ? await res.json() : {}; } catch { return {}; }
}

async function writeIndex(index) {
    const cache = await caches.open(META);
    await cache.put(INDEX_URL, new Response(JSON.stringify(index), { headers: { 'content-type': 'application/json' } }));
}

// Title of a stored recipe for the list on /offline, as plain text from the page. "at"
// is the last time the recipe was read; pre-stored favourites only get it once.
async function remember(path, title) {
    // Only the recipe itself is listed, not its cooking mode or edit page (/recipe/<id>/…).
    if (!/^\/recipe\/[^/]+$/.test(path) || typeof title !== 'string' || !title.trim()) return;
    const index = await readIndex();
    index[path] = { title: title.trim().slice(0, 200), at: Date.now() };
    await writeIndex(index);
}

async function forget(path) {
    const index = await readIndex();
    if (!(path in index)) return;
    delete index[path];
    await writeIndex(index);
}

async function readIndexResponse() {
    const index = await readIndex();
    const keys = await Promise.all([PAGES, AHEAD].map(async name => (await caches.open(name)).keys()));
    const stored = new Set(keys.flat().map(k => new URL(k.url).pathname));
    const recipes = Object.entries(index)
        .filter(([path]) => stored.has(path))
        .map(([path, { title, at }]) => ({ path, title, at }))
        .sort((a, b) => b.at - a.at);
    return new Response(JSON.stringify(recipes), { headers: { 'content-type': 'application/json', 'cache-control': 'no-store' } });
}

async function clearAll() {
    waiting = [];
    signedOutAt = Date.now();
    Object.assign(known, { stamp: null, look: null, since: Date.now(), heard: Date.now(), follows: false });
    for (const name of await caches.keys()) if (name.startsWith('dao-')) await caches.delete(name);
}
