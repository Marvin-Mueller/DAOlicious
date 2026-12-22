// A page shown from the store at an opening of the app (sw.js, "Opening the app") may be older
// than the household: the marks of yesterday, a note someone else has changed since. Until the
// check behind it has answered, a sheet with a form does not open; the tap is kept and opens it
// on the page that is right. So no form starts from old values, and none is open while a
// refresh waits for it.
(() => {
    if (!window.Blazor) return;

    const slowMs = 6000; // like NETWORK_WAIT_MS in sw.js: after that the stored page has to do
    const saves = 'form[method="post"]';
    let tapped = null; // the opener that was tapped: its sheet, which of its openers, the page
    let slowTimer;
    let waiting = null; // the button that shows it
    let offline = false; // no answer came: the page stays as it is until there is a connection

    const page = () => location.pathname + location.search;
    const mark = () => document.querySelector('[data-opening]');
    const dayOver = () => mark()?.dataset.opening === 'day-over';
    const openersOf = sheet => [...document.querySelectorAll('[popovertarget]')].filter(el => el.getAttribute('popovertarget') === sheet);

    const showWaiting = el => {
        if (el === waiting) return;
        waiting?.removeAttribute('data-tap-kept');
        waiting?.removeAttribute('aria-busy');
        waiting = el;
        if (!el) { window.dao.pending.done(); return; }
        el.setAttribute('data-tap-kept', '');
        el.setAttribute('aria-busy', 'true');
        window.dao.pending.start();
    };

    const openTapped = () => {
        clearTimeout(slowTimer);
        showWaiting(null);
        const tap = tapped;
        tapped = null;
        if (tap?.page === page()) openersOf(tap.sheet)[tap.index]?.click();
    };
    const release = () => {
        mark()?.removeAttribute('data-opening');
        openTapped();
    };

    // On the window, before the scripts that open sheets themselves (js/recipe-more.js).
    window.addEventListener('click', e => {
        const opener = e.target instanceof Element ? e.target.closest('[popovertarget]') : null;
        if (!opener || !mark() || offline) return;
        const id = opener.getAttribute('popovertarget');
        const sheet = document.getElementById(id);
        if (!sheet || sheet.contains(opener) || !(sheet.matches(saves) || sheet.querySelector(saves))) return;
        e.preventDefault();
        e.stopPropagation();
        tapped = { sheet: id, index: openersOf(id).indexOf(opener), page: page() };
        document.querySelectorAll('[popover]:popover-open').forEach(el => el.hidePopover()); // an open one would hold the refresh back
        // A row of a sheet that has just closed is out of sight: the button that opened the sheet shows it.
        const around = opener.closest('[popover]');
        showWaiting((around && openersOf(around.id)[0]) || opener);
        clearTimeout(slowTimer);
        // A page of yesterday goes on waiting: its "today" is wrong however slow the connection is.
        if (!dayOver()) slowTimer = setTimeout(release, slowMs);
    }, true);

    // The answer may bring other scripts and with them a full load (js/app.js): the tap comes along,
    // for that one load only.
    const KEPT = 'dao-kept-tap';
    window.dao.keepTap = () => {
        if (tapped) try { sessionStorage.setItem(KEPT, JSON.stringify(tapped)); } catch { /* no storage: the tap is lost */ }
    };
    try {
        tapped = JSON.parse(sessionStorage.getItem(KEPT));
        sessionStorage.removeItem(KEPT);
    } catch { /* no storage */ }
    if (tapped) setTimeout(openTapped); // once the scripts after this one listen too

    navigator.serviceWorker?.addEventListener('message', e => {
        const { type, path, answered } = e.data ?? {};
        if (type !== 'checked' || path !== page() || !mark()) return;
        if (answered || !dayOver()) { release(); return; }
        offline = true;
        openTapped();
    });

    Blazor.addEventListener('enhancedload', () => {
        offline = false;
        if (!mark()) openTapped();
    });
})();
