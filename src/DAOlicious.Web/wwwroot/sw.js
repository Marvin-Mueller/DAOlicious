// DAOlicious service worker: offline reading and the offline shopping list (ADR 0017).
//
// - Pages worth keeping (recipe list, recipes, shopping list, week plan, offline page) are fetched
//   from the network first and stored; without a connection the stored copy is shown,
//   with a slow connection (supermarket basement) after a few seconds as well.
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
const META = 'dao-meta-v1';
const OFFLINE_URL = '/offline';
const INDEX_URL = '/offline/index.json'; // answered here, never by the server
const MAX_PAGES = 80;
const MAX_ASSETS = 200;
// Tab icons: browsers may ask for them at any time, offline too, so they are stored on install.
const ICONS = ['/favicon.svg', '/favicon.png'];
// All styles and all scripts of the app, one file each: every stored page needs them, so they are
// never trimmed, and only the newest of each kind is kept.
const BUNDLE = /^\/(css|js)\/bundle\.[0-9a-f]+\.\1$/;
const MAX_KEEP = 30;
const NETWORK_WAIT_MS = 6000;
const BUNDLE_WAIT_MS = 2000; // shorter: a page's styles block it from showing at all
const RESTART_WAIT_MS = 45000;
const RESTART_CODES = [502, 503, 504];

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
    const current = [PAGES, ASSETS, META];
    event.waitUntil((async () => {
        for (const name of await caches.keys()) if (!current.includes(name)) await caches.delete(name);
        await self.clients.claim();
    })());
});

self.addEventListener('message', event => {
    const data = event.data ?? {};
    if (data.type === 'keep' && Array.isArray(data.links)) event.waitUntil(keep(data.links));
    if (data.type === 'title' && typeof data.path === 'string') event.waitUntil(remember(data.path, data.title));
    if (data.type === 'clear') event.waitUntil(clearAll());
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
        if (isFormPost(req, url)) event.respondWith(post(req));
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

// Pages whose stored copy is older than a tap the server has stored (js/instant.js, js/outbox.js).
const outdated = new Set();

async function post(req) {
    const res = await throughRestart(req);
    if (!res.ok) return res;
    // The shopping sync may go out from any page; it changes the list, not that page.
    if (new URL(req.url).pathname === '/shopping/sync') outdated.add('/shopping');
    else if (req.headers.has('x-dao-instant') && req.referrer) outdated.add(new URL(req.referrer).pathname);
    return res;
}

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

async function page(event, req, url) {
    const state = {};
    const network = throughRestart(req, state).then(res => {
        if (worthKeeping(res, url)) event.waitUntil(savePage(url, res.clone()));
        return res;
    });
    const cached = keepPage(url.pathname) ? await matchPage(url) : undefined;
    if (!cached) return network.catch(() => fallback(url));
    // A slow connection shows the stored copy after a few seconds; a restarting server is
    // waited for instead (the copy would hide that a tap did nothing). So is a re-render in place
    // after an instant tap: the page already shows more than the copy.
    const inPlace = () => outdated.has(url.pathname) && (req.headers.get('accept') ?? '').includes('blazor-enhanced-nav');
    const slow = new Promise(resolve => setTimeout(() => { if (!state.restarting && !inPlace()) resolve(cached); }, NETWORK_WAIT_MS));
    // A server error that outlasts the wait shows the stored copy as well.
    return Promise.race([network.then(res => (res.status >= 500 ? cached : res)), slow]).catch(() => cached);
}

const worthKeeping = (res, url) => res.ok && res.type === 'basic' && !res.redirected && keepPage(url.pathname)
    && (res.headers.get('content-type') ?? '').includes('text/html');

async function matchPage(url) {
    const cache = await caches.open(PAGES);
    // "/?filter=..." or another week offline: the list or week as last seen is better than nothing.
    const loose = url.pathname === '/' || url.pathname === '/week';
    const exact = await cache.match(pageKey(url));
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
    const stored = recipe ? await caches.open(PAGES).then(c => c.match(recipe + url.search)) : undefined;
    return stored ?? offlinePage();
}

async function offlinePage() {
    const cached = await caches.open(PAGES).then(c => c.match(OFFLINE_URL));
    return cached ?? new Response('<!DOCTYPE html><meta charset="utf-8"><title>Offline</title><p>Offline.</p>',
        { status: 503, headers: { 'content-type': 'text/html; charset=utf-8' } });
}

// Marked as a prefetch, so the server's usage counters do not take storing for reading.
async function storePage(url) {
    const res = await fetch(url.pathname + url.search, { credentials: 'same-origin', headers: { accept: 'text/html', purpose: 'prefetch' } });
    if (worthKeeping(res, url)) await savePage(url, res);
}

async function savePage(url, res) {
    outdated.delete(url.pathname);
    const cache = await caches.open(PAGES);
    const key = pageKey(url);
    await cache.delete(key); // re-insert: the most recent page is kept longest
    await cache.put(key, res);
    await trim(cache, MAX_PAGES, key => pinned(new URL(key.url).pathname), forget);
}

async function asset(event, req, url) {
    const cache = await caches.open(ASSETS);
    const cached = await cache.match(req);
    const isBundle = BUNDLE.test(url.pathname);
    if (cached && isBundle) return cached;
    // Past the browser's HTTP cache: it would answer an older bundle with the immutable header from
    // the days when that one was current, and it would replace the newest.
    const refresh = fetch(req, isBundle ? { cache: 'reload' } : undefined).then(async res => {
        // An old bundle address answers with today's content, not immutable: never stored as the old one.
        const current = !isBundle || (res.headers.get('cache-control') ?? '').includes('immutable');
        if (res.ok && res.type === 'basic' && current) {
            await cache.put(req, res.clone());
            if (isBundle) await dropOtherBundles(cache, url.pathname);
            await trim(cache, MAX_ASSETS, key => BUNDLE.test(new URL(key.url).pathname));
        }
        return res;
    });
    if (isBundle) {
        event.waitUntil(refresh.catch(() => { /* offline */ })); // may arrive after the stored one was shown
        return bundleOrStored(cache, url.pathname, refresh);
    }
    if (!cached) return refresh;
    if (!fingerprinted(url.pathname)) event.waitUntil(refresh.catch(() => { /* offline: keep the copy */ }));
    return cached;
}

const bundlesLike = async (cache, path) => (await cache.keys())
    .filter(k => new URL(k.url).pathname.match(BUNDLE)?.[1] === path.match(BUNDLE)[1]);

async function dropOtherBundles(cache, path) {
    for (const key of await bundlesLike(cache, path)) if (new URL(key.url).pathname !== path) await cache.delete(key);
}

// A page stored before a deploy names an older bundle: without a connection, or with one that does
// not answer in time, it gets the one the device holds, as the server does for old addresses.
async function bundleOrStored(cache, path, network) {
    const [key] = await bundlesLike(cache, path);
    const stored = key && await cache.match(key);
    const answer = network.catch(() => undefined);
    const res = await (stored ? Promise.race([answer, sleep(BUNDLE_WAIT_MS)]) : answer);
    return res?.ok ? res : stored ?? res ?? Response.error();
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
    const pages = await caches.open(PAGES);
    const stored = new Set((await pages.keys()).map(k => new URL(k.url).pathname));
    const recipes = Object.entries(index)
        .filter(([path]) => stored.has(path))
        .map(([path, { title, at }]) => ({ path, title, at }))
        .sort((a, b) => b.at - a.at);
    return new Response(JSON.stringify(recipes), { headers: { 'content-type': 'application/json', 'cache-control': 'no-store' } });
}

async function clearAll() {
    for (const name of await caches.keys()) if (name.startsWith('dao-')) await caches.delete(name);
}
