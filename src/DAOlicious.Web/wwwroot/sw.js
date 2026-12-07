// DAOlicious service worker: offline reading and the offline shopping list (ADR 0017).
//
// - Pages worth keeping (recipe list, recipes, shopping list, offline page) are fetched
//   from the network first and stored; without a connection the stored copy is shown,
//   with a slow connection (supermarket basement) after a few seconds as well.
// - Static files (CSS, JS, fonts, icons, recipe photos) come from the cache and are
//   refreshed in the background; fingerprinted files never change and are not refreshed.
// - A page that was never stored falls back to /offline, which lists the stored recipes.
// - Nothing else is touched: POSTs, /api, /ops, the Blazor circuit and other origins go
//   straight to the network. Ticking off the shopping list offline lives in js/app.js.
// The device keeps its own copy only: sign-out clears it ('clear' message below).

const PAGES = 'dao-pages-v1';
const ASSETS = 'dao-assets-v1';
const META = 'dao-meta-v1';
const OFFLINE_URL = '/offline';
const INDEX_URL = '/offline/index.json'; // answered here, never by the server
const MAX_PAGES = 80;
const MAX_ASSETS = 200;
const MAX_KEEP = 30;
const NETWORK_WAIT_MS = 6000;

const keepPage = path => path === '/' || path === '/einkauf' || path === OFFLINE_URL || path.startsWith('/recipe/');
const pinned = path => path === '/' || path === '/einkauf' || path === OFFLINE_URL;
const bypass = path => /^\/(_blazor|api|ops|healthz|teilen)(\/|$)/.test(path);
const isAsset = path => /^\/(_framework|_content|css|js|fonts|icons|recipe-images|rezept\/foto)\//.test(path)
    || /\.(css|js|woff2?|png|jpe?g|webp|gif|svg|ico|webmanifest)$/.test(path);
const fingerprinted = path => path.startsWith('/_framework/') || /\.[a-z0-9]{8,}\.(css|js|woff2|png|svg)$/.test(path);

// Cache key without the Blazor "enhanced navigation" accept header: a page is a page.
const pageKey = url => new Request(url.pathname + url.search);

self.addEventListener('install', event => {
    event.waitUntil(storePage(new URL(OFFLINE_URL, self.location.origin)).catch(() => { /* next visit */ }));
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
    if (data.type === 'keep' && Array.isArray(data.urls)) event.waitUntil(keep(data.urls));
    if (data.type === 'clear') event.waitUntil(clearAll());
});

self.addEventListener('fetch', event => {
    const req = event.request;
    if (req.method !== 'GET') return;
    const url = new URL(req.url);
    if (url.origin !== self.location.origin) return;
    if (url.pathname === INDEX_URL) { event.respondWith(readIndexResponse()); return; }
    if (bypass(url.pathname)) return;
    const html = req.mode === 'navigate' || (req.headers.get('accept') ?? '').includes('text/html');
    if (html) event.respondWith(page(event, req, url));
    else if (isAsset(url.pathname)) event.respondWith(asset(event, req, url));
});

async function page(event, req, url) {
    const network = fetch(req).then(res => {
        if (worthKeeping(res, url)) event.waitUntil(savePage(url, res.clone()));
        return res;
    });
    const cached = keepPage(url.pathname) ? await matchPage(url) : undefined;
    if (!cached) return network.catch(offlinePage);
    const slow = new Promise(resolve => setTimeout(() => resolve(cached), NETWORK_WAIT_MS));
    // A server error (machine starting, deploy) shows the stored copy as well.
    return Promise.race([network.then(res => (res.status >= 500 ? cached : res)), slow]).catch(() => cached);
}

const worthKeeping = (res, url) => res.ok && res.type === 'basic' && !res.redirected && keepPage(url.pathname)
    && (res.headers.get('content-type') ?? '').includes('text/html');

async function matchPage(url) {
    const cache = await caches.open(PAGES);
    // "/?filter=..." offline: the list as last seen is better than nothing.
    return await cache.match(pageKey(url)) ?? (url.pathname === '/' ? cache.match('/', { ignoreSearch: true }) : undefined);
}

async function offlinePage() {
    const cached = await caches.open(PAGES).then(c => c.match(OFFLINE_URL));
    return cached ?? new Response('<!DOCTYPE html><meta charset="utf-8"><title>Offline</title><p>Offline.</p>',
        { status: 503, headers: { 'content-type': 'text/html; charset=utf-8' } });
}

async function storePage(url) {
    const res = await fetch(url.pathname + url.search, { credentials: 'same-origin', headers: { accept: 'text/html' } });
    if (worthKeeping(res, url)) await savePage(url, res);
}

async function savePage(url, res) {
    const html = await res.clone().text();
    const cache = await caches.open(PAGES);
    const key = pageKey(url);
    await cache.delete(key); // re-insert: the most recent page is kept longest
    await cache.put(key, res);
    if (url.pathname.startsWith('/recipe/') && !url.search) await remember(url.pathname, recipeTitle(html));
    await trim(cache, MAX_PAGES, key => pinned(new URL(key.url).pathname), forget);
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
async function keep(urls) {
    const cache = await caches.open(PAGES);
    for (const href of urls.slice(0, MAX_KEEP)) {
        const url = new URL(href, self.location.origin);
        if (url.origin !== self.location.origin || !keepPage(url.pathname) || await cache.match(pageKey(url))) continue;
        try { await storePage(url); } catch { return; } // connection gone: try again next time
    }
}

async function trim(cache, max, keepKey = () => false, onDelete = async () => {}) {
    const keys = (await cache.keys()).filter(k => !keepKey(k));
    for (const key of keys.slice(0, Math.max(0, keys.length - max))) {
        await cache.delete(key);
        await onDelete(new URL(key.url).pathname);
    }
}

// Title of a stored recipe for the list on /offline (the page's only h1).
function recipeTitle(html) {
    const match = /<h1[^>]*>([\s\S]*?)<\/h1>/i.exec(html);
    const text = (match?.[1] ?? '').replace(/<[^>]*>/g, '').replace(/\s+/g, ' ').trim();
    return text.replace(/&amp;/g, '&').replace(/&lt;/g, '<').replace(/&gt;/g, '>')
        .replace(/&quot;/g, '"').replace(/&#(\d+);/g, (_, n) => String.fromCharCode(Number(n)))
        .replace(/&#x([0-9a-f]+);/gi, (_, n) => String.fromCharCode(parseInt(n, 16)));
}

async function readIndex() {
    const res = await caches.open(META).then(c => c.match(INDEX_URL));
    try { return res ? await res.json() : {}; } catch { return {}; }
}

async function writeIndex(index) {
    const cache = await caches.open(META);
    await cache.put(INDEX_URL, new Response(JSON.stringify(index), { headers: { 'content-type': 'application/json' } }));
}

async function remember(path, title) {
    if (!title) return;
    const index = await readIndex();
    index[path] = { title, at: Date.now() };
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
    const recipes = Object.entries(index)
        .map(([path, { title, at }]) => ({ path, title, at }))
        .sort((a, b) => b.at - a.at);
    return new Response(JSON.stringify(recipes), { headers: { 'content-type': 'application/json', 'cache-control': 'no-store' } });
}

async function clearAll() {
    for (const name of await caches.keys()) if (name.startsWith('dao-')) await caches.delete(name);
}
