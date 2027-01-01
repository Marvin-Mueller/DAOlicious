// DAOlicious service worker: offline reading and the offline shopping list (ADR 0017).
//
// - Pages worth keeping (recipe list, recipes, shopping list, week plan, offline page) are fetched
//   from the network first and stored; without a connection the stored copy is shown,
//   with a slow connection (supermarket basement) after a few seconds as well.
// - A stored page that is still current opens at once, without waiting for the network, and is
//   fetched again behind it (ADR 0089 point 5, "Current pages" below). At an opening of the app
//   that also goes for one that may be older ("Opening the app").
// - Tab pages, visible recipes and a pressed link are fetched ahead ("Pages loaded ahead").
// - Static files (CSS, JS, fonts, icons, recipe photos) come from the cache and are
//   refreshed in the background; fingerprinted files never change and are not refreshed.
// - A page that was never stored falls back to /offline, which lists the stored recipes.
// - While the server restarts (a deploy swaps the single machine, about half a minute), the
//   proxy answers 502/503/504: pages and form posts are retried for up to RESTART_WAIT_MS
//   instead of failing, and open pages get a 'restarting' message (js/app.js shows
//   "Reconnecting…"). A page without a stored copy that gets no answer at all for SILENT_MS says
//   'silent', which shows the same. A post is only repeated after such an answer, which means it never
//   reached the app.
// - Nothing else is touched: /api, /ops, the Blazor circuit and other origins go
//   straight to the network. Ticking off the shopping list offline lives in js/offline.js.
// The device keeps its own copy only: sign-out clears it ('clear' message below), and so does a
// sign-in that ended elsewhere (signInEnded below).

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
// All styles and all scripts of the app, one file each: every stored page needs them, so they are
// never trimmed, and only the newest of each kind is kept.
const BUNDLE = /^\/(css|js)\/bundle\.[0-9a-f]+\.\1$/;
const MAX_KEEP = 30;
const NETWORK_WAIT_MS = 6000;
const BUNDLE_WAIT_MS = 2000; // shorter: a page's styles block it from showing at all
const RESTART_WAIT_MS = 45000;
const SILENT_MS = 4000;
const RESTART_CODES = [502, 503, 504];

// Tabs and settings that only read household data. Without a query only: another day, person or
// "help for this page" would push the recipes out of the store.
const BARE_PAGES = ['/diary', '/profile', '/profile/groups', '/profile/areas', '/profile/language', '/help', '/news', '/roadmap'];
const keepUrl = url => keepPage(url.pathname) || (url.search === '' && BARE_PAGES.includes(url.pathname));
const keepPage = path => path === '/' || path === '/recipes' || path === '/shopping' || path === '/shopping/pantry' || path === '/week' || path === '/eating-out' || path === '/eating-out/menu' || path === '/eating-out/restaurants' || path === OFFLINE_URL || path.startsWith('/recipe/');
// The kitchen card (/eating-out) is pinned: restaurants often have no signal (ADR 0033). So are
// the restaurants beside it and the menus seen before, which their tab leads to.
const pinned = path => path === '/' || path === '/recipes' || path === '/shopping' || path === '/eating-out' || path === '/eating-out/menu' || path === '/eating-out/restaurants' || path === OFFLINE_URL;
const bypass = path => /^\/(_blazor|api|ops|healthz|share)(\/|$)/.test(path);
const isAsset = path => /^\/(_framework|_content|css|js|fonts|icons|recipe-images|market-logos|recipes\/photo|profile\/photo)\//.test(path)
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
    // The last one is the speech model (js/pages/speech-worker.js): hundreds of megabytes, loaded once.
    const current = [PAGES, AHEAD, ASSETS, META, 'dao-speech'];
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

// Pages whose stored copy is older than a tap the server has stored (js/instant.js, js/outbox.js),
// with the moment that tap was known to be stored.
const outdated = new Map();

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

// Opening the app -------------------------------------------------------------------------
// A full load with no window of ours on screen yet (home screen icon). Until the first paint the
// phone shows an empty screen, so a stored copy opens even when the device cannot tell whether it
// is current: a new day, or someone else's change while the app was closed. A copy with the newest
// stamp the device knows is no exception: it heard of nothing while it was closed. The fetch behind
// it corrects the page. Still waiting: a copy older than our own last post, from another look, of a
// polling page, or made for people or guests chosen for a day that is over or while a household settles in.
const OPENING_MAX_AGE_MS = 7 * 24 * 3600 * 1000;
async function isOpening(event, req) {
    if (req.mode !== 'navigate') return false;
    const windows = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    return windows.every(client => client.id === event.resultingClientId);
}

const dayIsOver = res => Date.now() >= until(res);
// An expired choice of people is gone from the cookies, which `known.look` cannot notice. A copy
// that says nothing about one is from before the server did, and has no marked buttons either.
const fitsTheDay = res => res.headers.has('x-dao-day-choice') && !(res.headers.get('x-dao-day-choice') === '1' && dayIsOver(res));
const opensTheApp = res => known.follows && !res.headers.has('x-dao-polls') && askedAt(res) >= known.since
    && Date.now() - askedAt(res) < OPENING_MAX_AGE_MS && res.headers.get('x-dao-look') === known.look && fitsTheDay(res);

// The settings consist of forms that send whole values: an old copy would undo someone else's change.
const opensOlder = url => !/^\/profile(\/|$)/.test(url.pathname);

async function openingCopy(url) {
    if (!opensOlder(url)) return undefined;
    for (const name of [PAGES, AHEAD]) {
        const copy = await caches.open(name).then(c => c.match(pageKey(url)));
        // A sheet that is open from the start would hold back the refresh and could send old values.
        if (copy && opensTheApp(copy) && await hasFiles(copy) && !/\sdata-open[\s=>]/.test(await copy.clone().text())) return copy;
    }
    return undefined;
}

// Such a copy says so (data-opening): until the check has answered, js/opening.js lets no sheet
// open that would send its values. On a copy from an earlier day "today" is that day, so
// buttons that would store something for it stay off until the fresh page is there.
async function asOpening(res) {
    const over = dayIsOver(res);
    let html = (await res.text()).replace(' data-live="', ` data-opening="${over ? 'day-over' : 'unchecked'}" data-live="`);
    if (over) html = html.replaceAll(' data-day-bound', ' disabled data-day-bound');
    return new Response(html, { status: res.status, statusText: res.statusText, headers: res.headers });
}

// The app always starts on this page, and an own post makes its copy untrusted: it is fetched
// again once no further post follows, so the next opening finds one.
const START = new URL('/', self.location.origin);
const START_CALM_MS = 1000;
let posts = 0;
async function renewStart() {
    const post = ++posts;
    await sleep(START_CALM_MS);
    if (post === posts && known.follows) await aheadCopy(START);
}

// A full load of a copy from before a deploy names the script files of that time. Without them the
// page would be dead, so it only opens when they are still here; a tab change keeps its scripts.
async function hasFiles(res) {
    const cache = await caches.open(ASSETS);
    const held = await Promise.all(filesOf(res).map(file => cache.match(new URL(file, self.location.origin))));
    return held.every(Boolean);
}

const filesOf = res => JSON.parse(res.headers.get('x-dao-files') ?? '[]');

async function storeFiles(files) {
    const cache = await caches.open(ASSETS);
    await Promise.all(files.map(async file => {
        const url = new URL(file, self.location.origin);
        if (url.origin === self.location.origin && !await cache.match(url)) await fetchAsset(cache, new Request(url), url);
    }));
}

// What a page shows, without what differs in every answer: the form key, fields that carry the
// time of the answer (js/app.js moves them on), Blazor's own markers, the script nonce and made-up ids.
const varies = /<input\b[^>]*\b(?:__RequestVerificationToken|data-now)\b[^>]*>|<!--[\s\S]*?-->|\bnonce="[^"]*"|\b[0-9a-f]{32}\b/g;
const shownBy = html => html.split(varies).join('');

// The fetch behind a page that opened at once: null when it was right, UNANSWERED without a usable
// answer, otherwise what is newer and
// since when that is known (`at`). With the same stamp the content decides: opening hours or the
// roadmap change without one. `scripts`: the script files of the server's page, which the page on
// screen compares with its running ones (js/app.js). An opening often meets a machine that restarts, so there it is waited for.
// `asking` is a request already on its way for the page: page() learns from it and stores it (`noted`).
const UNANSWERED = { unanswered: true };
async function check(url, shown, asking, opening) {
    const at = asking?.at ?? Date.now();
    let res, html;
    try {
        const req = new Request(pageKey(url), { credentials: 'same-origin', headers: { accept: 'text/html' } });
        res = await (asking?.answer ?? (opening ? throughRestart(req) : fetch(req)));
        html = await res.clone().text();
    } catch { return UNANSWERED; } // no connection: the copy stays
    if (signInEnded(res, url)) {
        await clearAll();
        return { stamp: null, at: known.since };
    }
    if (redirects(res) || [403, 404].includes(res.status)) { // recipe gone
        await distrust();
        return { stamp: null, at: known.since };
    }
    if (!worthKeeping(res, url)) return UNANSWERED;
    if (!asking) await learn(res, at);
    const [stamp, look] = [res.headers.get('x-dao-stamp'), res.headers.get('x-dao-look')];
    const kept = await (asking?.noted ?? savePage(url, res, at)).then(() => true, () => false);
    const files = filesIn(html);
    if (String(files) !== String(filesOf(shown))) await storeFiles(files).catch(() => { /* offline or storage full: the full load asks for them */ });
    const sameLook = look === shown.headers.get('x-dao-look');
    // Past its day the copy went out without its day buttons: only a refresh brings them back.
    if (!dayIsOver(shown) && sameLook && stamp === shown.headers.get('x-dao-stamp') && shownBy(html) === shownBy(await shown.text())) return null;
    // Storage full: the refresh must not meet the old copy again.
    if (!kept) await distrust();
    return { stamp: sameLook && stamp !== shown.headers.get('x-dao-stamp') ? stamp : null, at: kept ? at : known.since, scripts: files.filter(file => file.endsWith('.js')) };
}

// A page asks after it is on screen, so the answer never meets a page that is still loading.
async function answerShown(client, path) {
    await ready;
    if (!known.follows) {
        known.follows = true;
        await writeKnown();
    }
    const newer = await checks.get(path);
    if (!newer || newer.unanswered) client?.postMessage({ type: 'checked', path, answered: newer === null });
    // `late`: a check from before a post says nothing about the page after it, and a refresh would only
    // risk showing the copy from before the post on a slow connection.
    else client?.postMessage({ type: 'newer', path, stamp: newer.stamp, scripts: newer.scripts ?? [], late: newer.at < known.since });
    await restoreOfflinePage();
}

// Emptying the store (clearAll) took the offline page along; the next page behind the sign-in brings it back.
// A copy from before a deploy is fetched again too: nobody visits this page online, so it would stay
// for good and meet the new scripts with its old markup.
async function restoreOfflinePage() {
    const stored = () => caches.open(PAGES).then(cache => cache.match(OFFLINE_URL));
    const copy = await stored();
    if (copy && await hasFiles(copy)) return;
    try {
        await storePage(new URL(OFFLINE_URL, self.location.origin));
        const fresh = await stored();
        if (fresh) await storeFiles(filesOf(fresh));
    } catch { /* next page */ }
}

// The sign-in can end elsewhere (a removed passkey, a deleted household): the server then refuses
// the page or leads to the sign-in page. A full load follows that redirect itself, so there it
// shows as a request for the sign-in page.
const SIGN_IN_PATH = '/sign-in';
const signInEnded = (res, url) => res.status === 401
    || (res.ok && (url.pathname === SIGN_IN_PATH || (res.redirected && new URL(res.url).pathname === SIGN_IN_PATH)));

// Pages loaded ahead (js/ahead.js decides which) ------------------------------------------
const AHEAD_AT_ONCE = 2;
const ahead = new Map(); // address -> its fetch: the copy, or null when there is none to use
let waiting = [];
let lanes = 0;

// Only addresses whose GET changes nothing: a menu draft or a scan in the query stores something.
const loadsAhead = url => url.origin === self.location.origin && followsChanges(url)
    && (url.search === '' || url.pathname === '/recipes' || url.pathname === '/week' || url.pathname.startsWith('/recipe/'));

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
    return await inTurn(() => putAhead(url, copy.clone())) ? copy : null;
}

async function putAhead(url, copy) {
    const pages = await caches.open(PAGES);
    const kept = await pages.match(pageKey(url)) !== undefined;
    const cache = kept ? pages : await caches.open(AHEAD);
    if (!await put(cache, pageKey(url), copy)) return false;
    if (!kept) await trim(cache, MAX_AHEAD);
    return true;
}

// Sign-out and the deletion of an account or household all post here; the server then empties the
// caches (Clear-Site-Data). A page asked for before that must not be put back afterwards.
const endsSignIn = url => url.pathname.startsWith('/account/');
let signedOutAt = 0;

async function formPost(event, req, url) {
    const res = await throughRestart(req);
    if (endsSignIn(url)) signedOutAt = Date.now();
    // The shopping sync may go out from any page; it changes the list, not that page.
    if (res.ok && url.pathname === '/shopping/sync') outdated.set('/shopping', Date.now());
    else if (res.ok && req.headers.has('x-dao-instant') && req.referrer) outdated.set(new URL(req.referrer).pathname, Date.now());
    // Pages asked for while it ran may show the time before it.
    event.waitUntil(distrust());
    event.waitUntil(learn(res, Date.now()));
    if (!endsSignIn(url)) event.waitUntil(renewStart());
    return res;
}

async function page(event, req, url) {
    const at = Date.now();
    await ready;
    const path = url.pathname + url.search;
    checks.delete(path);
    // A copy loaded ahead is always fetched again (`asking`: already on its way): that request counts as the reading and
    // moves the page into the store of read ones.
    const open = (stored, asking, opening = false) => {
        const guess = stored.headers.has('x-dao-ahead');
        if (guess || opening || at - askedAt(stored) > RECENT_MS) {
            // Moved first, so the page counts as read offline even when the check fails.
            const moved = guess ? moveToRead(url).catch(() => { /* storage full */ }) : Promise.resolve();
            const shown = stored.clone();
            const behind = moved.then(() => check(url, shown, asking, opening));
            checks.set(path, behind);
            event.waitUntil(behind);
        }
        return stored;
    };
    if (opensAtOnce(req, url)) {
        const opening = await isOpening(event, req);
        const stored = opening ? await openingCopy(url) : await currentCopy(url);
        if (stored && opening) return asOpening(open(stored, undefined, true));
        if (stored && (req.mode !== 'navigate' || await hasFiles(stored))) return open(stored);
    }

    const state = {};
    const asking = throughRestart(req, state);
    // Registered now: once the slow-connection copy below has answered, the event is over and takes
    // nothing more, but the answer that still arrives has to be stored.
    const noted = asking.then(res => {
        if (signInEnded(res, url)) return clearAll();
        // An address that only redirects did something first (chose the people, the language).
        const acted = redirects(res);
        return Promise.all([
            acted && distrust(),
            learn(res, acted ? Date.now() : at),
            worthKeeping(res, url) && savePage(url, res.clone(), at),
        ]);
    });
    event.waitUntil(noted.catch(() => { /* offline or storage full: the older copy stays */ }));
    // On its way already since the press: whichever answer is here first is shown. The page is asked
    // for beside it, not after it: that request is the reading and the check behind the early
    // answer, and the only one to show when the early one follows a running job.
    const early = opensAtOnce(req, url) ? ahead.get(path) : undefined;
    let pressed;
    const usable = early?.then(async copy => {
        if (!copy || askedAt(copy) < known.since || (req.mode === 'navigate' && !await hasFiles(copy))) throw new Error('not usable');
        return pressed = copy;
    });
    const network = !early ? asking
        : Promise.any([usable, asking]).then(res => (res === pressed ? open(res.clone(), { answer: asking, at, noted }) : res));
    const cached = keepUrl(url) ? await matchPage(url) : undefined;
    if (!cached) return sayWhenSilent(network, state).catch(() => fallback(url));
    // A slow connection shows the stored copy after a few seconds; a restarting server is
    // waited for instead (the copy would hide that a tap did nothing). So is a re-render in place
    // after an instant tap: the page already shows more than the copy.
    const inPlace = () => outdated.has(url.pathname) && (req.headers.get('accept') ?? '').includes('blazor-enhanced-nav');
    const showCached = () => {
        // Read now, so a later guess must not push it out.
        if (cached.headers.has('x-dao-ahead')) event.waitUntil(moveToRead(url, true).catch(() => { /* storage full */ }));
        return afterWaiting(cached);
    };
    const slow = new Promise(resolve => setTimeout(() => { if (!state.restarting && !inPlace()) resolve(null); }, NETWORK_WAIT_MS));
    // A server error that outlasts the wait shows the stored copy as well.
    return Promise.race([network.then(res => (res.status >= 500 ? null : res)), slow])
        .catch(() => null).then(res => res ?? showCached());
}

// While the host moves the machine, the proxy holds a request for half a minute before it answers
// at all. Without a copy to show, the page says so ('silent', js/connection.js) until then.
async function sayWhenSilent(network, state) {
    let said = false;
    const timer = setTimeout(() => {
        if (state.restarting) return;
        said = true;
        void tell('silent');
    }, SILENT_MS);
    try {
        return await network;
    } finally {
        clearTimeout(timer);
        if (said) await tell('restarted');
    }
}

// The copy cannot tell a waking machine from a slow connection, but the time was lost on the way and
// not in the page: marked like a page that woke the machine (Operations/MachineWake.cs), so
// js/connection.js does not report the page as slow.
function afterWaiting(copy) {
    const headers = new Headers(copy.headers);
    headers.set('server-timing', 'cold');
    return new Response(copy.body, { status: copy.status, statusText: copy.statusText, headers });
}

// `loose`: the copy shown may be another week's (matchPage); it moves under its own address.
const moveToRead = (url, loose = false) => inTurn(async () => {
    const [pages, guesses] = [await caches.open(PAGES), await caches.open(AHEAD)];
    let [key] = await guesses.keys(pageKey(url));
    if (!key && loose) [key] = await guesses.keys(url.pathname, { ignoreSearch: true });
    const copy = key && await guesses.match(key);
    if (!copy || !await put(pages, key, copy)) return;
    await guesses.delete(key);
    await trim(pages, MAX_PAGES, key => pinned(new URL(key.url).pathname), forget);
});

const redirects = res => res.redirected || res.type === 'opaqueredirect';
const worthKeeping = (res, url) => res.ok && !res.headers.has('x-dao-once') && res.type === 'basic' && !res.redirected && keepUrl(url)
    && (res.headers.get('content-type') ?? '').includes('text/html');

async function matchPage(url) {
    const cache = await caches.open(PAGES);
    // "/recipes?filter=..." or another week offline: the list or week as last seen is better than nothing.
    const loose = url.pathname === '/' || url.pathname === '/recipes' || url.pathname === '/week';
    const exact = await cache.match(pageKey(url)) ?? await caches.open(AHEAD).then(c => c.match(pageKey(url)));
    if (exact) return exact;
    // The kitchen card never matches loosely like the list: another person's card would
    // look the same in full screen. Only a stored card of the same person (or the same
    // "Today for" card) in another language stands in (ADR 0033).
    if (url.pathname === '/eating-out') return samePersonCard(cache, url);
    if (!loose) return undefined;
    return await cache.match(url.pathname, { ignoreSearch: true })
        ?? caches.open(AHEAD).then(c => c.match(url.pathname, { ignoreSearch: true }));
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

// One write at a time, so that two answers for the same page cannot overtake each other.
let saved = Promise.resolve();
function inTurn(write) {
    const turn = saved.then(write);
    saved = turn.catch(() => { /* reported to the caller */ });
    return turn;
}

// Only inside inTurn. False when the copy was not kept.
async function put(cache, key, copy) {
    const at = askedAt(copy);
    const held = await cache.match(key);
    // A slow answer never replaces one asked for later; a moment in the future is a clock set back.
    if (held && askedAt(held) > at && askedAt(held) <= Date.now()) return false;
    if (at <= signedOutAt) return false;
    await cache.delete(key); // re-insert: the most recent page is kept longest
    await cache.put(key, copy);
    if (at > signedOutAt) return true;
    await cache.delete(key); // signed out while it was written
    return false;
}

async function savePage(url, res, at) {
    const copy = await storedCopy(res, at);
    return inTurn(() => putPage(url, copy, at));
}

async function putPage(url, copy, at) {
    const cache = await caches.open(PAGES);
    const key = pageKey(url);
    if (!await put(cache, key, copy)) return;
    if (at >= (outdated.get(url.pathname) ?? 0)) outdated.delete(url.pathname);
    await caches.open(AHEAD).then(c => c.delete(key));
    await trim(cache, MAX_PAGES, key => pinned(new URL(key.url).pathname), forget);
}

// The copy notes when it was asked for, until when its stamp stands (the server says for how many
// seconds, so a wrong clock on the device does no harm) and its own CSS and JS files. Blazor only
// patches in an answer that carries its header, which the server sends to enhanced navigation
// alone; a copy from a full load without it would make the next tab change a full load again. A
// page that follows a running job asks again every few seconds (js/app.js, data-autorefresh) and
// must not meet its own old copy.
async function storedCopy(res, at) {
    const html = await res.text();
    const headers = new Headers(res.headers);
    headers.set('x-dao-asked', String(at));
    headers.set('blazor-enhanced-nav', 'allow');
    headers.delete('content-encoding'); // the body is already unpacked
    headers.delete('content-length');
    headers.delete('server-timing'); // a waking machine delayed that load, not the next look at the copy
    if (html.includes('data-autorefresh="')) headers.set('x-dao-polls', '1');
    headers.set('x-dao-until', String(at + 1000 * Number(headers.get('x-dao-stamp-seconds') ?? 0)));
    headers.set('x-dao-files', JSON.stringify(filesIn(html)));
    return new Response(html, { status: res.status, statusText: res.statusText, headers });
}

const filesIn = html => [...html.matchAll(/<(?:script|link)\b[^>]*?\b(?:src|href)="([^"]+\.(?:css|js))"/g)].map(m => m[1]);

async function asset(event, req, url) {
    const cache = await caches.open(ASSETS);
    const cached = await cache.match(req);
    const isBundle = BUNDLE.test(url.pathname);
    if (cached && isBundle) return cached;
    const refresh = fetchAsset(cache, req, url);
    if (isBundle) {
        event.waitUntil(refresh.catch(() => { /* offline */ })); // may arrive after the stored one was shown
        return bundleOrStored(cache, url.pathname, refresh);
    }
    if (!cached) return refresh;
    if (!fingerprinted(url.pathname)) event.waitUntil(refresh.catch(() => { /* offline: keep the copy */ }));
    return cached;
}

async function fetchAsset(cache, req, url) {
    const isBundle = BUNDLE.test(url.pathname);
    // Past the browser's HTTP cache: it would answer an older bundle with the immutable header from
    // the days when that one was current, and it would replace the newest.
    const res = await fetch(req, isBundle ? { cache: 'reload' } : undefined);
    // An old bundle address answers with today's content, not immutable: never stored as the old one.
    const current = !isBundle || (res.headers.get('cache-control') ?? '').includes('immutable');
    if (res.ok && res.type === 'basic' && current) {
        await cache.put(req, res.clone());
        if (isBundle) await dropOtherBundles(cache, url.pathname);
        await trim(cache, MAX_ASSETS, key => BUNDLE.test(new URL(key.url).pathname));
    }
    return res;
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
    const keys = await Promise.all([PAGES, AHEAD].map(async name => (await caches.open(name)).keys()));
    const stored = new Set(keys.flat().map(k => new URL(k.url).pathname));
    const recipes = Object.entries(index)
        .filter(([path]) => stored.has(path))
        .map(([path, { title, at }]) => ({ path, title, at }))
        .sort((a, b) => b.at - a.at);
    return new Response(JSON.stringify(recipes), { headers: { 'content-type': 'application/json', 'cache-control': 'no-store' } });
}

// Only what this worker stored: shopping ticks waiting in localStorage (js/offline.js) stay.
async function clearAll() {
    waiting = [];
    signedOutAt = Date.now();
    Object.assign(known, { stamp: null, look: null, since: Date.now(), heard: Date.now(), follows: false });
    for (const name of await caches.keys()) if (name.startsWith('dao-')) await caches.delete(name);
}
