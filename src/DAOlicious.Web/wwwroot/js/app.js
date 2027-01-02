// Small progressive enhancement on top of Blazor's enhanced navigation (static SSR).
// Everything works without it; it only removes visible jumps:
//  - a navigation that ends on the same page keeps the scroll position
//    (theme switch, save buttons, filters), unless the URL targets an anchor;
//  - a submitted form shows a quiet busy state and is not sent twice;
//  - a submit that cannot reach the server says so instead of failing silently;
//  - pages marked data-autorefresh re-render in place instead of reloading;
//  - a toast replays when the same action is repeated; open sheets close;
//  - the recipe search runs while typing and never loses what was typed;
//  - a form marked data-autosubmit (a single switch) is sent when it changes, a typed date
//    when its field is left; a field marked
//    data-submit-via="<button id>" sends that button's form with that button when it changes;
//  - a form marked data-upload is sent as soon as files are chosen (photo import);
//    photos in an input[data-resize] are shrunk in the browser first (to that many pixels);
//    data-busy-timeout gives slow uploads more time before "failed" shows;
//  - a form marked data-after-options waits for a data-autosubmit form that is still being sent;
//  - share boxes ([data-share-from]) offer the system share sheet and copying where the
//    browser has them; a sheet marked data-open opens after the page loads;
//  - a page marked data-live follows a version stream (Server-Sent Events) and re-renders in
//    place when someone else changed it; never while text is typed, a sheet is open or a form
//    is busy; it lets go after 10 minutes without use so idle tabs do not keep the server awake.
(() => {
    if (!window.Blazor) return; // blazor.web.js missing: plain page loads, nothing to smooth

    const busyTimeoutMs = 10000;
    let origin = null;
    let timer;
    let liveTimer;
    let busyTimer;
    let busyUntil = 0;
    const failAfter = ms => {
        clearTimeout(busyTimer);
        busyUntil = performance.now() + ms;
        busyTimer = setTimeout(failed, ms);
    };

    const remember = () => {
        clearTimeout(timer); // a pending auto-refresh must not overtake this navigation
        clearTimeout(liveTimer); // nor a live one: the page that arrives is compared again
        origin = { path: location.pathname, y: window.scrollY };
        quiet = false;
        leavePage();
    };
    // The next patch only refreshes the page, nothing the person did: it must not open the
    // sheet again that the address once opened, scroll to a marked place or replay a toast.
    let quiet = false;
    // An order that waits until the options are saved: { form, submitter, path, until }
    let heldBack = null;
    // Such a refresh starts only while the person is not busy, but they may open a sheet or type
    // before it lands: what they did meanwhile stays.
    let catchingUp = false;
    const typedMeanwhile = new Map(); // field -> its value (or whether it is checked) and what it belongs to
    // Another page may use the same sheets and fields: nothing of this one goes along.
    const leavePage = () => {
        catchingUp = false;
        heldBack = null;
        typedMeanwhile.clear();
    };
    window.addEventListener('popstate', leavePage);
    // A design token (css/tokens.css) for motion drawn in script, a duration in milliseconds.
    const token = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    const ms = name => { const value = token(name); return parseFloat(value) * (value.endsWith('ms') ? 1 : 1000) || 0; };
    window.dao = { remember, token, ms }; // remember: js/offline.js refreshes the shopping list in place

    // Not a tap that itself waits for the refresh (js/opening.js): it must not hold it back.
    const busy = '[aria-busy="true"]:not([data-tap-kept])';
    const clearBusy = () => {
        clearTimeout(busyTimer);
        busyUntil = 0;
        document.querySelectorAll('[aria-busy="true"]').forEach(el => el.removeAttribute('aria-busy'));
    };

    let lastButton = null;

    // The server is restarting and the service worker retries (js/connection.js): give the
    // busy form more time before "failed" shows.
    window.dao.holdBusy = ms => {
        if (!document.querySelector(busy)) return;
        if (performance.now() + ms > busyUntil) failAfter(ms); // a form with a longer limit keeps it
    };

    // Error next to the button the person just pressed (it stays visible for the retry);
    // without a button it floats as a toast.
    // Texts come from the server in the reader's language (#dao-texts in MainLayout.razor).
    const texts = () => document.getElementById('dao-texts')?.dataset ?? {};
    const text = key => texts()['text' + key[0].toUpperCase() + key.slice(1)] ?? '';

    // keep: a re-render of this page is about to follow and must not take the message away.
    // Nor may a refresh the person did not start (quiet), before or after the message shows.
    let keptNotice = null;
    let shownAt = 0;
    const openSheet = () => {
        try { return document.querySelector(':popover-open:not(.notice--client)'); } catch { return null; } // no popover support
    };
    // An open sheet lies above everything in the page: over it the toast has to be a popover too,
    // but no longer than that, because an open popover holds refreshes and gestures back.
    const float = el => {
        const covered = openSheet();
        if (covered) el.popover = 'manual'; else el.removeAttribute('popover');
        document.body.append(el);
        if (covered) el.showPopover();
    };
    const sinkToast = () => {
        if (!openSheet()) document.querySelectorAll('.notice--client[popover]').forEach(el => el.removeAttribute('popover'));
    };
    document.addEventListener('toggle', e => { if (e.newState === 'closed') sinkToast(); }, true); // does not bubble
    document.addEventListener('animationend', e => {
        if (e.animationName !== 'toast-out' || !e.target.matches('.notice--client')) return;
        dismissNotice(e.target);
    });
    // Also out of a re-render on its way, which would put it back.
    const dismissNotice = el => {
        if (keptNotice === el) keptNotice = null;
        el.remove();
    };
    const showNotice = (el, button = null, keep = false) => {
        document.querySelectorAll('.notice--client').forEach(old => old.remove());
        if (button?.isConnected) (button.parentElement ?? button).before(el);
        else float(el);
        keptNotice = keep || (quiet && !button) ? el : null;
        shownAt = performance.now();
    };
    const showError = (title, message, button, keep = false) => {
        const el = document.createElement('div');
        el.className = button ? 'notice notice--error notice--client' : 'notice notice--error notice--toast notice--client';
        el.setAttribute('role', 'alert');
        const body = document.createElement('div');
        body.className = 'notice__body';
        const strong = document.createElement('strong');
        strong.className = 'notice__title';
        strong.textContent = title;
        body.append(strong, document.createTextNode(message));
        el.append(body);
        showNotice(el, button, keep);
    };
    // Back after a re-render as if it had never left: no second entry, the same end, and no
    // second announcement by a screen reader (the role is what makes it speak).
    const putBack = el => {
        el.removeAttribute('role');
        float(el);
        el.getAnimations().forEach(a => { a.currentTime = performance.now() - shownAt; });
    };
    // The next action makes a floating message old. On the window, because js/instant.js and
    // js/offline.js keep the submits they handle from the document.
    window.addEventListener('submit', () => {
        document.querySelectorAll('.notice--toast.notice--client').forEach(el => el.remove());
        keptNotice = null;
    }, true);

    window.dao.showError = showError; // js/instant.js: "Nicht gespeichert"
    window.dao.showNotice = showNotice; // js/remove-undo.js: "Entfernt · Rückgängig"
    window.dao.dismissNotice = dismissNotice;

    const failed = () => {
        if (!document.querySelector(busy)) return;
        clearBusy();
        origin = null;
        heldBack = null; // a later save must not send an order that seemed to have failed
        showError(text('failed'), text('failedHint'), lastButton);
        window.dispatchEvent(new Event('dao:failed')); // js/pages/scanner.js starts its camera again, js/invite-code.js shows what it closed
    };

    // Forms marked data-geolocate (markets page) first fill their hidden lat/lon from the
    // browser's location, rounded to about 1 km, then submit; a refusal shows data-geo-error.
    // Runs on window in the capture phase, before the busy state and Blazor see the submit.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.matches('form[data-geolocate]')) return;
        if (form.dataset.geoReady) {
            // Second pass with fresh coordinates: let it through, then clear them so a later
            // "Neu laden" asks for the location again instead of resending old values.
            delete form.dataset.geoReady;
            setTimeout(() => { form.elements.lat.value = ''; form.elements.lon.value = ''; }, 0);
            return;
        }
        e.preventDefault();
        e.stopImmediatePropagation();
        const submitter = e.submitter;
        const fail = () => showError(form.dataset.geoError ?? '', form.dataset.geoHint ?? '', submitter);
        if (!navigator.geolocation) { fail(); return; }
        navigator.geolocation.getCurrentPosition(pos => {
            form.elements.lat.value = pos.coords.latitude.toFixed(2);
            form.elements.lon.value = pos.coords.longitude.toFixed(2);
            form.dataset.geoReady = '1';
            form.requestSubmit(submitter);
        }, fail, { timeout: 15000, maximumAge: 600000 });
    }, true);

    let tapped = null; // the link whose page is on its way
    document.addEventListener('click', e => {
        const a = e.target instanceof Element ? e.target.closest('a[href]') : null;
        if (a && a.origin === location.origin) { remember(); tapped = a; }
        // A segmented switch that stays on this page ("Original · Angepasst") shows the tap
        // at once, while the other text is fetched and patched in place.
        if (a?.classList.contains('segmented__item') && a.pathname === location.pathname && !e.defaultPrevented
            && !e.metaKey && !e.ctrlKey && !e.shiftKey && !e.altKey) {
            a.parentElement.querySelectorAll('.segmented__item[aria-current]').forEach(el => el.removeAttribute('aria-current'));
            a.setAttribute('aria-current', 'page');
        }
    }, true);

    // A link marked data-activate (Bring!) opens its new tab as usual; at the same time the
    // named form is posted from this page, which has the cookies and the login (a new tab in
    // an installed iPhone app has neither). Once it is through, the page reloads to data-after.
    document.addEventListener('click', e => {
        const a = e.target instanceof Element ? e.target.closest('a[data-activate]') : null;
        const form = a && document.getElementById(a.dataset.activate);
        if (!form) return;
        fetch(form.action, { method: 'POST', body: new FormData(form), credentials: 'same-origin', keepalive: true })
            .then(r => {
                if (!r.ok || !form.dataset.after) return;
                remember();
                Blazor.navigateTo(form.dataset.after, { replaceHistoryEntry: true });
            })
            .catch(() => { /* offline: Bring! shows an empty import, the button stays for a retry */ });
    });

    document.addEventListener('submit', e => {
        const form = e.target;
        // Double tap. A form shared by the buttons of many rows (data-busy-per-button, diary) only
        // holds back the same button: the next row's tap is another action.
        const sender = (form.hasAttribute('data-busy-per-button') && e.submitter) || form;
        if (sender.getAttribute('aria-busy') === 'true') { e.preventDefault(); return; }
        if (!navigator.onLine) {
            e.preventDefault();
            showError(text('offline'), text('offlineHint'), e.submitter);
            window.dispatchEvent(new Event('dao:failed'));
            return;
        }
        remember();
        lastButton = e.submitter ?? null;
        form.setAttribute('aria-busy', 'true');
        e.submitter?.setAttribute('aria-busy', 'true');
        failAfter(Number(form.dataset.busyTimeout) || busyTimeoutMs);
    }, true);

    // Live search (form[data-live-search]): navigate shortly after typing stops, replacing
    // the history entry (back leaves the list instead of stepping through every letter).
    // Empty fields are left out of the URL. If a response arrives while the person kept
    // typing, the typed text wins and is searched next (the patch must never eat letters).
    const searchDelayMs = 250;
    let searchTimer;
    let typed = null;
    let asked = null; // the text last searched for
    const searchInput = () => document.querySelector('form[data-live-search] input[type="search"]');

    const liveSearch = form => {
        const params = new URLSearchParams();
        for (const [key, value] of new FormData(form)) if (value !== '') params.append(key, value);
        const query = params.toString();
        asked = form.querySelector('input[type="search"]').value;
        remember();
        Blazor.navigateTo(new URL(form.action).pathname + (query ? '?' + query : ''), { replaceHistoryEntry: true });
    };

    const scheduleSearch = form => {
        clearTimeout(searchTimer);
        searchTimer = setTimeout(() => liveSearch(form), searchDelayMs);
    };

    document.addEventListener('input', e => {
        const input = e.target;
        if (!(input instanceof HTMLInputElement) || input.type !== 'search') return;
        const form = input.closest('form[data-live-search]');
        if (!form) return;
        typed = input.value;
        scheduleSearch(form);
    });

    document.addEventListener('submit', e => {
        const form = e.target;
        if (!form.matches?.('form[data-live-search]')) return;
        const emptied = [...form.elements].filter(el => el.name && !el.disabled && el.value === ''
            && !((el.type === 'radio' || el.type === 'checkbox') && !el.checked));
        emptied.forEach(el => { el.dataset.name = el.name; el.removeAttribute('name'); });
        setTimeout(() => emptied.forEach(el => { el.name = el.dataset.name; delete el.dataset.name; }));
    }, true);

    const keepTyped = () => {
        const input = searchInput();
        if (!input || typed === null) return;
        // The server tidies spaces; that is still the same search.
        const answered = input.value.trim() === typed.trim();
        if (input.value !== typed) {
            input.value = typed;
            input.setSelectionRange(typed.length, typed.length);
        }
        // Searched for exactly this and got another page: a stored copy, and the next try would bring it again.
        const stored = !answered && asked === typed;
        if (stored) showError(text('offline'), text('offlineSearch'));
        if (answered || stored) typed = null;
        else scheduleSearch(input.form);
    };

    // Photos (input[data-resize]) are shrunk to at most 1600 px (or the number in the attribute) as JPEG before they are sent:
    // phone photos of 4-12 MB become a few hundred KB. Anything that cannot be decoded
    // (or a browser without canvas.toBlob) is sent as it is; the server checks it anyway.
    const maxSide = 1600;
    const shrink = async (file, side) => {
        try {
            const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
            const scale = Math.min(1, side / Math.max(bitmap.width, bitmap.height));
            const canvas = document.createElement('canvas');
            canvas.width = Math.round(bitmap.width * scale);
            canvas.height = Math.round(bitmap.height * scale);
            canvas.getContext('2d').drawImage(bitmap, 0, 0, canvas.width, canvas.height);
            bitmap.close();
            const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.82));
            return blob ? new File([blob], file.name.replace(/\.[^.]*$/, '') + '.jpg', { type: 'image/jpeg' }) : file;
        } catch {
            return file;
        }
    };

    // Typing "28" into a date field reports a change for the "2" already: a typed date is sent
    // when its field is left or on Enter, one picked in the calendar right away.
    const typedDates = new Map(); // field -> changed since the first key
    const sendTypedDate = field => {
        const changed = typedDates.get(field);
        typedDates.delete(field);
        if (changed) field.form?.requestSubmit();
    };
    document.addEventListener('keydown', e => {
        if (!(e.target instanceof HTMLInputElement) || e.target.type !== 'date' || !e.target.closest('form[data-autosubmit]')) return;
        if (e.key === 'Enter') sendTypedDate(e.target);
        else if (!typedDates.has(e.target)) typedDates.set(e.target, false);
    });
    document.addEventListener('focusout', e => sendTypedDate(e.target));

    // "Save" right after choosing a photo waits for the small copy, else the full-size file would go out.
    const shrinking = new Map(); // file field -> its photos still being made smaller
    const waitingForms = new WeakSet();
    window.addEventListener('submit', async e => {
        const form = e.target;
        const pending = () => [...shrinking].filter(([field]) => field.form === form).map(([, work]) => work);
        if (!pending().length) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        if (waitingForms.has(form)) return;
        waitingForms.add(form);
        while (pending().length) await Promise.all(pending());
        waitingForms.delete(form);
        if (form.isConnected) form.requestSubmit(e.submitter);
    }, true);

    // Tapping "order" right out of a typed option: that option is still being saved, and a second
    // post would make the browser drop the first. It goes out with the page that brings the saved
    // options, unless that takes too long or the person has left.
    window.addEventListener('submit', e => {
        if (!e.target.matches?.('form[data-after-options]') || !optionsOnTheWay()) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        heldBack = { form: e.target, submitter: e.submitter, path: location.pathname, until: Date.now() + busyTimeoutMs };
        e.submitter?.setAttribute('aria-busy', 'true');
    }, true);
    const sendHeldBack = () => {
        const held = heldBack;
        heldBack = null;
        if (held?.form.isConnected && held.path === location.pathname && Date.now() < held.until) held.form.requestSubmit(held.submitter);
    };

    // One after the other: ten camera photos decoded at once can use up a phone's memory.
    const shrinkAll = async (chosen, side) => {
        const files = new DataTransfer();
        for (const file of chosen) files.items.add(await shrink(file, side));
        return files.files;
    };

    document.addEventListener('change', async e => {
        const form = e.target instanceof Element ? e.target.closest('form[data-autosubmit]') : null;
        if (typedDates.has(e.target)) typedDates.set(e.target, true);
        else form?.requestSubmit();
        const via = e.target instanceof HTMLElement && e.target.dataset.submitVia
            ? document.getElementById(e.target.dataset.submitVia) : null;
        if (via instanceof HTMLButtonElement && via.form) via.form.requestSubmit(via);
        const input = e.target instanceof HTMLInputElement && e.target.files?.length ? e.target : null;
        if (!input) return;
        if (input.hasAttribute('data-resize') && window.DataTransfer) {
            input.closest('label')?.setAttribute('aria-busy', 'true'); // the form itself is marked on submit
            const work = shrinkAll([...input.files], Number(input.dataset.resize) || maxSide);
            shrinking.set(input, work);
            const small = await work;
            if (shrinking.get(input) !== work) return; // another choice was made meanwhile, that one counts
            input.files = small;
            shrinking.delete(input);
            input.closest('label')?.removeAttribute('aria-busy');
        }
        input.closest('form[data-upload]')?.requestSubmit();
    });

    // Sharing a text field's content: the system share sheet (WhatsApp, Messages, Mail, ...)
    // where the browser has one, copying where the clipboard is available. Both buttons start
    // hidden; without the clipboard the read-only text field stays as the fallback.
    const armShare = () => document.querySelectorAll('[data-share-from]').forEach(box => {
        const field = document.getElementById(box.dataset.shareFrom);
        const share = box.querySelector('[data-share]');
        const copy = box.querySelector('[data-copy]');
        if (share) share.hidden = typeof navigator.share !== 'function';
        const canCopy = typeof navigator.clipboard?.writeText === 'function';
        if (copy) copy.hidden = !canCopy;
        if (field && field.labels) [field, ...field.labels].forEach(el => { el.hidden = canCopy; });
    });

    document.addEventListener('click', async e => {
        const button = e.target instanceof Element ? e.target.closest('[data-share], [data-copy]') : null;
        const box = button?.closest('[data-share-from]');
        if (!box) return;
        const field = document.getElementById(box.dataset.shareFrom);
        const value = field?.value ?? '';
        const status = box.querySelector('[data-copy-status]');
        if (button.hasAttribute('data-share')) {
            try {
                await navigator.share({ title: box.dataset.shareTitle, text: value });
            } catch {
                // Cancelled by the person or refused by the browser: nothing to report.
            }
            return;
        }
        try {
            await navigator.clipboard.writeText(value);
            if (status) status.textContent = status.dataset.copyStatus;
            // A short pulse confirms each copy, also a second one whose status text stays the same.
            [button, status].forEach(el => {
                if (!el) return;
                el.removeAttribute('data-copied');
                void el.offsetWidth; // restarts the animation
                el.setAttribute('data-copied', '');
            });
        } catch {
            if (field) { field.hidden = false; field.select(); } // copy by hand instead
        }
    });

    // Off again once played or cut short by closing the sheet, which would replay it on opening.
    // A cancel from a restart arrives late, while the new animation already runs: keep that one.
    ['animationend', 'animationcancel'].forEach(type => document.addEventListener(type, e => {
        if (e.animationName !== 'confirm-pulse' && e.animationName !== 'instant-fade') return;
        const restarted = type === 'animationcancel'
            && e.target.getAnimations().some(a => a.animationName === e.animationName);
        if (!restarted) e.target.removeAttribute('data-copied');
    }));

    // A redirect after a form post loses its #fragment in enhanced navigation; the page marks
    // where the person should land instead (e.g. their own settings after "that's me").
    const scrollToMarked = () => document.querySelector('[data-scroll-here]')?.scrollIntoView({ block: 'start', behavior: 'instant' });

    // The mark is used up: a form that is kept over a re-render (data-permanent) would open it again.
    const openMarkedSheet = () => {
        const sheet = document.querySelector('[popover][data-open]:not(:popover-open)');
        if (wereOpen.includes(sheet)) {
            reopen(sheet);
            // A larger text size pushes the choice itself off the screen.
            if (sheet.contains(tapped)) tapped.scrollIntoView({ block: 'nearest', behavior: 'instant' });
        } else sheet?.showPopover();
        sheet?.removeAttribute('data-open');
    };

    // A form inside an open sheet (a chip, the guest stepper, a note) changes something and the
    // person goes on in the same sheet: it stays open after the enhanced re-render, together
    // with the sheets it was opened from (a substitute inside a "why" sheet). A form that is
    // the sheet itself is its "Save" and closes it, as does data-close-sheet.
    let keepSheets = [];
    const isOpen = el => { try { return el.matches(':popover-open'); } catch { return false; } }; // no popover support
    document.addEventListener('submit', e => {
        const form = e.target;
        keepSheets = [];
        typedMeanwhile.clear();
        if (!(form instanceof HTMLFormElement) || form.matches('[popover], [data-close-sheet]')) return;
        for (let sheet = form.parentElement?.closest('[popover]'); sheet; sheet = sheet.parentElement?.closest('[popover]')) {
            if (!sheet.id || !isOpen(sheet)) break;
            keepSheets.unshift(sheet.id); // outermost first
        }
    }, true);
    // Leaving a data-autosubmit field by tapping a button that opens a sheet sends the form first:
    // the page that arrives keeps that sheet open and fills it with the new values, except the
    // fields the person has typed into while it was on its way.
    const isCheck = field => field.type === 'checkbox' || field.type === 'radio';
    // The patch goes by position: when someone else adds or removes a dish, an open sheet can turn
    // into the one of its neighbour. Its id and title say what it is about; a sheet filled in by
    // script (js/shop-move.js) loses its title with the patch and no longer counts as the same.
    const sheetSubject = sheet => `${sheet.id} ${document.getElementById(sheet.getAttribute('aria-labelledby'))?.textContent.trim()}`;
    const openedFor = new WeakMap(); // sheet -> what it was about when it opened
    // The browser keeps the scroll position of a closed sheet, so it would open without its title.
    // Set before it opens: a field the browser then focuses may still scroll into view. Only an
    // element with a box can scroll, hence the display for that moment. It is gone again, without
    // a transition, before the sheet opens, or its opening would not start from @starting-style.
    const toTop = sheet => {
        const closing = sheet.getClientRects().length > 0; // still on its way out
        const { display, transition } = sheet.style;
        if (!closing) Object.assign(sheet.style, { display: 'block', transition: 'none' });
        sheet.scrollTop = 0;
        if (closing) return;
        sheet.style.display = display;
        sheet.getClientRects(); // applies it
        sheet.style.transition = transition;
    };
    let reopening = false; // the person goes on where they were
    const reopen = sheet => {
        reopening = true;
        try { sheet.showPopover(); } finally { reopening = false; }
    };
    let wereOpen = []; // sheets open when the patch arrived and still the same ones after it
    document.addEventListener('beforetoggle', e => {
        if (e.newState !== 'open' || !(e.target instanceof HTMLElement)) return;
        openedFor.set(e.target, sheetSubject(e.target));
        if (!reopening && e.target.matches('.sheet')) toTop(e.target);
    }, true);
    const fieldSubject = field => {
        const sheet = field.closest('[popover]');
        const row = sheet ? sheetSubject(sheet)
            : [...field.form?.querySelectorAll('input[type="hidden"]:not([name^="__"], [data-state])') ?? []].map(h => h.value).join(' ');
        return [row, field.name, isCheck(field) ? field.value : ''].join('\n');
    };
    const optionsOnTheWay = () => document.querySelector('form[data-autosubmit][aria-busy="true"]') !== null;
    document.addEventListener('click', e => {
        const id = e.target instanceof Element ? e.target.closest('button[popovertarget]')?.getAttribute('popovertarget') : null;
        const sheet = id && optionsOnTheWay() ? document.getElementById(id) : null;
        if (sheet) keepSheets = isOpen(sheet) ? keepSheets.filter(k => k !== id) : [...keepSheets, id];
    });
    document.addEventListener('input', e => {
        const sheet = e.target instanceof Element ? e.target.closest('[popover]') : null;
        if (!catchingUp && !(sheet && keepSheets.includes(sheet.id) && optionsOnTheWay())) return;
        typedMeanwhile.delete(e.target); // back to the end: of a group of radios the last one tapped wins
        typedMeanwhile.set(e.target, { value: isCheck(e.target) ? e.target.checked : e.target.value, of: fieldSubject(e.target) });
    });
    // A choice in a sheet closed again without sending it is given up (js/filter-sheet.js).
    document.addEventListener('toggle', e => {
        if (e.newState !== 'closed' || !(e.target instanceof Element) || !e.target.matches('[popover]')) return;
        [...typedMeanwhile.keys()].filter(f => isCheck(f) && e.target.contains(f)).forEach(f => typedMeanwhile.delete(f));
    }, true);

    const closeSheets = () => {
        let open = [];
        try { open = [...document.querySelectorAll(':popover-open:not(.notice--client)')]; } catch { return; } // no popover support
        const keep = catchingUp ? open.filter(p => openedFor.get(p) === sheetSubject(p)).map(p => p.id) : keepSheets;
        keepSheets = [];
        catchingUp = false;
        typedMeanwhile.forEach(({ value, of }, field) => {
            if (fieldSubject(field) !== of) return;
            const key = isCheck(field) ? 'checked' : 'value';
            if (field[key] !== value) field[key] = value;
        });
        typedMeanwhile.clear();
        // By id only: a choice of language changes the title of the sheet it was made in.
        wereOpen = open.filter(p => openedFor.get(p)?.startsWith(`${p.id} `));
        open.filter(p => !keep.includes(p.id)).forEach(p => p.hidePopover());
        keep.map(id => document.getElementById(id))
            .filter(el => el?.matches('[popover]') && !isOpen(el))
            .forEach(reopen);
        sinkToast(); // a sheet the patch took away closes without an event
    };

    // Live pages (ADR 0089): one stream for every page sends the household's data stamp; one that
    // differs from the page's own means the page would look different now, usually because
    // someone else changed something. Pages marked data-live-hold (cooking mode, long edit
    // forms) never follow: a refresh would take away what the person has on screen. Only while the page is visible and someone used it in the last
    // minutes: an open connection keeps the Fly machine awake (ADR 0003), so an idle tab lets go
    // and picks up again (with one version check) on the next tap, key or focus.
    const liveIdleMs = 10 * 60 * 1000;
    let source = null;
    let idleTimer;
    let lastUse = Date.now();
    let latestStamp = null;
    let passed = new Set(); // stamps this page was at before its own instant actions
    let tried = null; // the stamp the last refresh was made for
    const liveEl = () => document.querySelector('[data-live-hold]') ? null : document.querySelector('[data-live]');
    // Typed text counts even without focus (a closed phone keyboard blurs the field).
    const typedFields = () => [...document.querySelectorAll('main textarea, main input:not([type]), main input[type="text"], main input[type="search"], main input[type="number"], main input[type="url"], main input[type="email"]')]
        .filter(el => el.value !== el.defaultValue);
    const searching = () => !!document.querySelector('[data-fsearch] input:focus')?.value;
    // So does a choice in a form that is not sent yet (a select, a switch, a picked file), until
    // it is undone or its sheet is closed. A form that already shows its done state has sent it.
    const touched = new Set();
    const isDefault = el => {
        if (el instanceof HTMLSelectElement) {
            const start = [...el.options].findIndex(o => o.defaultSelected);
            return el.selectedIndex === Math.max(0, start);
        }
        if (el.type === 'checkbox' || el.type === 'radio') return el.checked === el.defaultChecked;
        return el.type === 'file' ? el.files.length === 0 : el.value === el.defaultValue;
    };
    const chosenSomewhere = () => [...touched].some(el => {
        const sheet = el.closest('[popover]');
        const done = el.closest('form')?.querySelector('[data-instant-done]:not([hidden])');
        return el.isConnected && !done && (!sheet || isOpen(sheet)) && !isDefault(el);
    });
    document.addEventListener('change', e => {
        if (e.target instanceof Element && e.target.matches('main form[method="post"] :is(select, [type="checkbox"], [type="radio"], [type="range"], [type="date"], [type="time"], [type="file"])')) touched.add(e.target);
    });
    // A view that lives in the page only (the full-screen kitchen card, an open map popup) says
    // so with data-live-busy while it is open; js/instant.js counts its posts on the way.
    const busyHere = (typed = typedFields().length > 0 || searching()) => typed || chosenSomewhere() || openSheet() !== null || window.dao.saving > 0
        || document.querySelector(`${busy}, [data-live-busy]`) !== null;
    // Open <details> (done items, "clear list") are not in the server HTML: reopen them after
    // a live re-render, matched by class and position.
    let openDetails = null;
    const detailsKey = d => d.className + '#' + [...document.querySelectorAll('main details')].filter(o => o.className === d.className).indexOf(d);
    const keepDetails = () => {
        if (openDetails === null) return;
        document.querySelectorAll('main details').forEach(d => { if (openDetails.has(detailsKey(d))) d.open = true; });
        openDetails = null;
    };
    const refreshInPlace = path => {
        openDetails = new Set([...document.querySelectorAll('main details[open]')].map(detailsKey));
        remember();
        quiet = true;
        catchingUp = true;
        keptNotice ??= document.querySelector('.notice--toast.notice--client');
        Blazor.navigateTo(path, { replaceHistoryEntry: true });
    };
    // js/instant.js: what only the server can show after an instant action.
    // Query keys in drop only describe an earlier action: their toast must not come back. Like a
    // live refresh it waits while a sheet is open or text is typed, but not for text left behind in
    // a closed sheet: nobody comes back to that, and the page would stay stale. onStart runs when
    // the re-render really begins.
    const visible = el => el.checkVisibility?.() ?? el.getClientRects().length > 0;
    let refreshTimer;
    window.dao.refresh = (drop = [], onStart = () => {}) => {
        const path = location.pathname;
        const whenFree = () => {
            clearTimeout(refreshTimer);
            if (location.pathname !== path) return; // the next page came fresh from the server
            if (busyHere(typedFields().some(visible))) { refreshTimer = setTimeout(whenFree, 400); return; }
            const query = new URLSearchParams(location.search);
            drop.forEach(key => query.delete(key));
            const search = query.toString();
            onStart();
            refreshInPlace(path + (search && '?' + search));
        };
        whenFree();
    };
    // js/instant.js: the answer to an instant action names the stamp before and after it. A page
    // that was up to date before shows the action already, so it takes over the new stamp.
    window.dao.adoptStamp = (before, after) => {
        const el = liveEl();
        if (after) tellWorker({ type: 'stamp', stamp: after, own: true });
        if (!el || !before || !after || el.dataset.liveVersion !== before) return;
        passed.add(before);
        el.dataset.liveVersion = after;
    };
    // Stored pages open at once (sw.js, "Current pages"). Every page on screen reports itself;
    // when the service worker opened it from its store and the server's copy has turned out
    // newer, it answers and the page refreshes in place like for a live change. A browser
    // without a live stream reports nothing: it would not hear of changes in between.
    const worker = 'serviceWorker' in navigator ? navigator.serviceWorker : null;
    const tellWorker = message => { if (typeof EventSource === 'function') worker?.controller?.postMessage(message); };
    window.dao.tellWorker = tellWorker; // js/ahead.js
    const here = () => location.pathname + location.search;
    let newerTimer;
    const reportShown = () => {
        clearTimeout(newerTimer);
        tellWorker({ type: 'shown', path: here() });
    };
    // The first visit: the page was up before the worker took over.
    worker?.addEventListener('controllerchange', reportShown);
    const onHold = () => document.querySelector('[data-live-hold]') !== null;
    // A tap on its way to another page: a refresh or a full load now would undo it.
    let leftAt = -Infinity;
    Blazor.addEventListener('enhancednavigationstart', () => { leftAt = performance.now(); });
    const leaving = () => performance.now() - leftAt < busyTimeoutMs;
    const showNewer = path => {
        clearTimeout(newerTimer);
        if (path !== here() || onHold()) return;
        if (busyHere() || leaving()) newerTimer = setTimeout(() => showNewer(path), 2000);
        else refreshInPlace(path);
    };
    // Since a deploy the pages have other scripts, which only start in a full load. That is about the
    // scripts running here, not those a stored copy names, so it stays due after a tab change and
    // until the person is not busy.
    const running = new Set([...document.scripts].map(el => el.getAttribute('src')));
    let fullTimer;
    const loadInFull = () => {
        clearTimeout(fullTimer);
        if (busyHere() || onHold() || leaving() || !navigator.onLine) fullTimer = setTimeout(loadInFull, 1000);
        else { window.dao.keepTap?.(); location.reload(); }
    };
    worker?.addEventListener('message', e => {
        const { type, path, stamp, scripts = [], late } = e.data ?? {};
        if (type !== 'newer') return;
        if (scripts.some(file => !running.has(file))) { loadInFull(); return; }
        // Still the stored page of an opening (js/opening.js): no post and no live refresh has
        // rendered it anew, so it takes every answer.
        if (document.querySelector('[data-opening]')) showNewer(path);
        // Otherwise not when the live stream has already refreshed it: the page shows that stamp.
        else if (!late && !(stamp && liveEl()?.dataset.liveVersion === stamp)) showNewer(path);
    });
    // A stored page opens hours after it was made: its "when" fields (data-now holds the moment the
    // server filled them) move on by the time since. A time the person typed stays.
    const wallClock = ms => new Date(ms).toISOString().slice(0, 16);
    const moveNow = () => document.querySelectorAll('input[data-now]').forEach(el => {
        // The field shows whole minutes, so whole minutes are counted: rests would add up.
        const made = Math.floor(Number(el.dataset.now) / 60000);
        const minutes = Math.floor(Date.now() / 60000) - made;
        if (!(minutes >= 1)) return;
        const now = wallClock(Date.parse(el.defaultValue + 'Z') + minutes * 60000);
        const typed = el.value !== el.defaultValue;
        el.max = now;
        el.defaultValue = now;
        if (!typed) el.value = now;
        el.dataset.now = String((made + minutes) * 60000);
    });
    document.addEventListener('toggle', e => { if (e.newState === 'open') moveNow(); }, true);
    const liveCheck = latest => {
        clearTimeout(liveTimer);
        latestStamp = latest;
        // A short delay lets our own post's re-render land first: then nothing is left to do.
        liveTimer = setTimeout(() => {
            const el = liveEl();
            // A stamp the page has passed comes late, and one a refresh did not reach (another
            // device chose other people meanwhile) would only refresh again.
            if (!el || latest === el.dataset.liveVersion || passed.has(latest) || latest === tried) return;
            if (busyHere()) { liveCheck(latest); return; }
            // The page answers a form post, so it was rendered with the change that raised the stamp.
            if (!el.dataset.liveVersion) { el.dataset.liveVersion = latest; return; }
            tried = latest;
            refreshInPlace(location.pathname + location.search);
        }, busyHere() ? 2000 : 400);
    };
    // An HTTP error on reconnect (a deploy's 502, a 401) closes an EventSource for good:
    // reopen it ourselves, waiting a little longer each time.
    let retryTimer;
    let retryDelay = 5000;
    // Safari (iPhone) holds window.print() back while any request is still open, and the
    // stream never ends: the dialog only came up after leaving the page. js/print.js closes
    // the stream first; it opens again once the dialog is done (or after a minute at most).
    let printing = false;
    let printTimer;
    const resumeLive = () => {
        clearTimeout(printTimer);
        if (!printing) return;
        printing = false;
        armLive();
    };
    window.dao.pauseLive = () => {
        printing = true;
        armLive();
        clearTimeout(printTimer);
        printTimer = setTimeout(resumeLive, 60000);
    };
    window.addEventListener('afterprint', resumeLive);
    const armLive = () => {
        clearTimeout(retryTimer);
        clearTimeout(idleTimer);
        const el = liveEl();
        const idleFor = Date.now() - lastUse;
        // Offline: no stream and no reconnects (each try is a failed request); "online" reopens it.
        const url = el && !printing && navigator.onLine && document.visibilityState === 'visible' && idleFor < liveIdleMs ? el.dataset.live : null;
        if (url) idleTimer = setTimeout(armLive, liveIdleMs - idleFor);
        if (source && source.readyState !== EventSource.CLOSED && source.url.endsWith(url ?? '\u0000')) return;
        source?.close();
        source = null;
        latestStamp = null;
        clearTimeout(liveTimer);
        if (!url || typeof EventSource !== 'function') return;
        const live = source = new EventSource(url);
        live.onopen = () => { retryDelay = 5000; };
        live.onmessage = e => {
            tellWorker({ type: 'stamp', stamp: e.data });
            liveCheck(e.data);
        };
        live.onerror = () => {
            if (live !== source || live.readyState !== EventSource.CLOSED) return; // browser retries itself
            retryTimer = setTimeout(armLive, retryDelay);
            retryDelay = Math.min(retryDelay * 2, 60000);
        };
    };
    const used = () => {
        const wasIdle = Date.now() - lastUse >= liveIdleMs;
        lastUse = Date.now();
        if (wasIdle || (!source && liveEl())) armLive();
    };
    ['pointerdown', 'keydown'].forEach(type => document.addEventListener(type, used, { capture: true, passive: true }));
    window.addEventListener('focus', used);
    window.addEventListener('offline', armLive);
    // Back online: ticks made offline go to the server first (js/offline.js), so the stream's
    // version check sees the merged list and not the stale one.
    window.addEventListener('online', () => {
        if (window.dao.pendingSync?.()) window.addEventListener('dao:synced', armLive, { once: true });
        else armLive();
    });
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'visible') lastUse = Date.now(); // coming back counts as use
        armLive();
    });

    // A failed enhanced fetch surfaces as an unhandled rejection: unlock and tell the person.
    window.addEventListener('unhandledrejection', failed);

    const armAutoRefresh = () => {
        clearTimeout(timer);
        const el = document.querySelector('[data-autorefresh]');
        if (!el) return;
        timer = setTimeout(() => {
            // A list that only follows a background import (data-autorefresh-polite) waits while
            // text is typed or a sheet is open; status areas inside a sheet refresh as before.
            // With the value "visible", text left in a closed sheet does not hold it back.
            const polite = el.dataset.autorefreshPolite;
            if (polite !== undefined && busyHere(polite === 'visible' ? typedFields().some(visible) : undefined)) { armAutoRefresh(); return; }
            remember();
            catchingUp = polite !== undefined;
            Blazor.navigateTo(location.pathname + location.search, { replaceHistoryEntry: true });
        }, Number(el.dataset.autorefresh) || 2000);
    };

    Blazor.addEventListener('enhancedload', () => {
        clearBusy();
        leftAt = -Infinity;
        touched.clear();
        passed = new Set();
        const refreshed = quiet;
        if (!refreshed) tried = null;
        quiet = false;
        // Blazor patches the body only; keep <html lang> in step after a language switch.
        if (texts().lang) document.documentElement.lang = texts().lang;
        document.querySelectorAll('.notice--client').forEach(el => { if (el !== keptNotice) el.remove(); });
        if (keptNotice && !keptNotice.isConnected) putBack(keptNotice); // the patch drops what the server did not send
        keptNotice = null;
        window.dao.keepRows?.(); // js/page-motion.js: real row heights, or the old spot shows other rows
        if (origin && origin.path === location.pathname && !location.hash) {
            window.scrollTo({ top: origin.y, behavior: 'instant' });
        } else if (origin && !location.hash) {
            // A form that ends on another page (person saved -> overview) starts at the top.
            window.scrollTo({ top: 0, behavior: 'instant' });
        }
        origin = null;
        if (!refreshed) scrollToMarked();
        // Enhanced form posts patch the page in place; close the sheets, except the one the
        // person is still working in.
        closeSheets();
        armShare();
        if (!refreshed) openMarkedSheet();
        tapped = null;
        // A repeated action (save twice) keeps the same toast element: play it again.
        if (!refreshed) document.querySelectorAll('.notice--toast:not(.notice--client)').forEach(el => {
            el.getAnimations().forEach(a => { a.cancel(); a.play(); });
        });
        keepTyped();
        keepDetails();
        armAutoRefresh();
        armLive();
        moveNow();
        reportShown();
        // The stream speaks for the cookies it was opened with ("Today for"): once a page of its
        // own differs from what it last sent, a new stream says what is current. Comparing with
        // the old one would refresh the page over and over after choosing other people.
        const el = liveEl();
        if (source && latestStamp !== null && el && el.dataset.liveVersion !== latestStamp) {
            source.close();
            source = null;
            armLive();
        }
        sendHeldBack();
    });

    // Back/forward cache: never show a page frozen in its busy state.
    window.addEventListener('pageshow', clearBusy);

    armShare();
    openMarkedSheet();
    scrollToMarked();
    armAutoRefresh();
    armLive();
    moveNow();
    reportShown();
})();
