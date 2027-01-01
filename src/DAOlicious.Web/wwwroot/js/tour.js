// Guided tours: a spotlight on one element plus a short text, step by step.
// Never blocking: the page stays usable, "Skip", Escape or navigating away end the
// tour, and nothing starts on its own. A tour starts from a link with ?tour=<id> (the
// query is removed again). Tours and labels come from the server in the reader's language
// (#dao-tours, News/Tours.cs). Steps point at elements marked data-tour="<target>"; a step
// whose element is missing or hidden is skipped. A step on another page navigates there
// first (enhanced navigation, no reload). Finished or skipped tours are remembered in the
// cookie dao-tours, so the server can mark them in the help.
// Doing what a step says (a form post that reloads the same page) keeps the tour going.
// "What's new" chains the tours of new features and the one-step tours of changes with a
// spot (ids n-<key>, ?tour=a,n-1f2e3d&new=1); then every step also links to all news, so
// the changelog is one tap away. A step without a target points at the page title; a
// path ending in /* (e.g. /recipe/*) opens the first matching link, usually from the list.
(() => {
    const stateKey = 'dao-tour';
    const gap = 12;     // px between element and text box
    const margin = 12;  // px to the viewport edge
    let spot = null;
    let tip = null;
    let current = null; // { id, step, target, news }
    let navigating = false;
    let seen = [];      // step indexes already shown in this tour (kept across pages)
    let cached = null;  // steps of the running tour: the news steps are only on its first page

    const data = () => {
        try { return JSON.parse(document.getElementById('dao-tours')?.textContent || '{}'); }
        catch { return {}; }
    };
    const reduced = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    // The page the state belongs to goes along, so an enhanced load of that page (e.g.
    // after a form post the step asked for) resumes the tour instead of ending it.
    const save = s => { try { sessionStorage.setItem(stateKey, JSON.stringify({ ...s, page: location.pathname })); } catch { /* private mode */ } };
    const load = () => { try { return JSON.parse(sessionStorage.getItem(stateKey) || 'null'); } catch { return null; } };
    const clear = () => { try { sessionStorage.removeItem(stateKey); } catch { /* private mode */ } };

    const known = id => {
        const { tours = {} } = data();
        return id.split(',').filter(t => /^[a-z0-9-]+$/.test(t) && Object.hasOwn(tours, t));
    };

    const remember = id => {
        const done = new Set((document.cookie.match(/(?:^|; )dao-tours=([^;]*)/)?.[1] ?? '').split('.').filter(Boolean));
        // Only ids of known feature tours reach the cookie, never raw text from the URL
        // (the one-step news tours n-<key> are covered by the "seen" cookie).
        known(id).filter(t => !t.startsWith('n-')).forEach(t => done.add(t));
        const secure = location.protocol === 'https:' ? '; Secure' : '';
        document.cookie = `dao-tours=${[...done].join('.')}; Path=/; Max-Age=34560000; SameSite=Lax${secure}`;
    };

    // Content of a closed <details> keeps its client rects in Chromium: checkVisibility knows better.
    // What leaves the bar while the page is scrolled (css/shell.css) comes back in render(); right
    // after a page change it still counts as hidden although the new page is at its top.
    const hidden = el => getComputedStyle(el).visibility === 'hidden';
    const visible = el => el.getClientRects().length > 0 && (!hidden(el) || el.closest('.topbar') !== null)
        && (el.checkVisibility?.() ?? !el.closest('details:not([open]) > :not(summary)'));
    // A row inside a closed "⋯" sheet is shown through the button that opens the sheet.
    const opener = name => {
        const sheet = document.querySelector(`[data-more-sheet] [data-tour="${CSS.escape(name)}"]`)?.closest('[data-more-sheet]');
        return sheet?.id ? [...document.querySelectorAll(`[popovertarget="${CSS.escape(sheet.id)}"]`)].find(visible) ?? null : null;
    };
    // Something inside a closed fold is shown through the fold's heading.
    const foldOf = name => {
        let heading = null;
        for (let n = document.querySelector(`[data-tour="${CSS.escape(name)}"]`); n; n = n.parentElement) {
            if (n instanceof HTMLDetailsElement && !n.open) heading = n.querySelector(':scope > summary');
        }
        return heading && visible(heading) ? heading : null;
    };
    const findTarget = name => name
        ? [...document.querySelectorAll(`[data-tour="${CSS.escape(name)}"]`)].find(visible) ?? opener(name) ?? foldOf(name)
        : [...document.querySelectorAll('main h1, h1')].find(visible) ?? null;
    // "/recipe/*" matches /recipe/<id> (one more segment), not /recipe/<id>/cook.
    const matches = (path, pathname) => path.endsWith('/*')
        ? pathname.startsWith(path.slice(0, -1)) && pathname.split('/').length === path.split('/').length
        : path === pathname;
    const onPage = path => !path || matches(path, location.pathname);
    // Where a step on another page goes: the page itself, or for "/x/*" the first such link
    // here (or the recipe list, which has them). Null: nowhere to go, skip the step.
    const destination = path => {
        if (!path.endsWith('/*')) return path;
        const link = [...document.querySelectorAll('a[href]')]
            .map(a => a.getAttribute('href').split(/[?#]/)[0])
            .find(h => matches(path, h));
        return link ?? (location.pathname !== '/recipes' ? '/recipes' : null);
    };
    const isFixed = el => {
        for (let n = el; n && n !== document.body; n = n.parentElement) {
            const p = getComputedStyle(n).position;
            if (p === 'fixed' || p === 'sticky') return true;
        }
        return false;
    };

    const close = finished => {
        if (current && finished) remember(current.id);
        current = null;
        cached = null;
        clear();
        spot?.remove();
        tip?.remove();
        spot = tip = null;
        window.removeEventListener('resize', place);
        document.removeEventListener('keydown', onKey);
    };

    const onKey = e => { if (e.key === 'Escape') close(true); };

    function place() {
        if (!current || !spot || !tip) return;
        const el = current.target;
        if (!el.isConnected) { close(false); return; }
        const fixed = isFixed(el);
        const r = el.getBoundingClientRect();
        const ox = fixed ? 0 : window.scrollX;
        const oy = fixed ? 0 : window.scrollY;
        const pad = 6;
        spot.style.position = tip.style.position = fixed ? 'fixed' : 'absolute';
        Object.assign(spot.style, {
            left: `${r.left + ox - pad}px`, top: `${r.top + oy - pad}px`,
            width: `${r.width + pad * 2}px`, height: `${r.height + pad * 2}px`,
        });
        const vw = document.documentElement.clientWidth;
        const vh = window.innerHeight;
        const w = Math.min(tip.offsetWidth, vw - margin * 2);
        const h = tip.offsetHeight;
        const below = vh - r.bottom >= h + gap + margin || r.top < h + gap + margin;
        const top = below ? r.bottom + pad + gap : r.top - pad - gap - h;
        const left = Math.max(margin, Math.min(r.left + r.width / 2 - w / 2, vw - w - margin));
        tip.style.left = `${left + ox}px`;
        tip.style.top = `${top + oy}px`;
        tip.dataset.side = below ? 'below' : 'above';
    }

    const build = () => {
        spot = document.createElement('div');
        spot.className = 'tour-spot';
        spot.setAttribute('aria-hidden', 'true');
        tip = document.createElement('div');
        tip.className = 'tour-tip';
        tip.setAttribute('role', 'dialog');
        tip.setAttribute('aria-modal', 'false');
        tip.setAttribute('aria-labelledby', 'tour-tip-title');
        tip.setAttribute('aria-describedby', 'tour-tip-text');
        document.body.append(spot, tip);
        window.addEventListener('resize', place);
        document.addEventListener('keydown', onKey);
    };

    const show = (id, index, news) => {
        const { tours = {}, labels = {} } = data();
        if (!cached) {
            id = known(id).join(',');
            cached = id ? id.split(',').flatMap(t => tours[t]) : [];
        }
        const steps = cached;
        if (!steps.length) { close(false); return; }

        // Skip steps whose element is not on this page (e.g. no recipes yet).
        for (; index < steps.length; index++) {
            const step = steps[index];
            if (!onPage(step.path)) {
                const to = destination(step.path);
                if (!to) continue;
                save({ id, step: index, news, seen, steps });
                navigating = true;
                Blazor.navigateTo(to);
                return;
            }
            const target = findTarget(step.target) ?? (step.page ? findTarget(null) : null);
            if (target) { render(id, index, steps, target, labels, news); return; }
        }
        current = { id };
        close(true);
    };

    const render = (id, index, steps, target, labels, news) => {
        // Enhanced navigation patches <body> and drops the appended nodes, so a tour that
        // moved to another page rebuilds them (and re-adds the listeners exactly once).
        if (!tip?.isConnected) {
            spot?.remove();
            tip?.remove();
            window.removeEventListener('resize', place);
            document.removeEventListener('keydown', onKey);
            build();
        }
        current = { id, step: index, target, news };
        if (!seen.includes(index)) seen = [...seen, index];
        save({ id, step: index, news, seen, steps });
        // Earlier steps count only if they were shown; later ones if they are on another
        // page or have their element here. Keeps "2 of 5" steady across pages.
        const available = (s, i) => i <= index
            ? seen.includes(i)
            : onPage(s.path) ? findTarget(s.target) || (s.page && findTarget(null)) : destination(s.path) !== null;
        const shown = steps.map((s, i) => [s, i]).filter(([s, i]) => available(s, i)).map(([, i]) => i);
        const last = shown[shown.length - 1] === index;
        const step = steps[index];

        tip.replaceChildren();
        const head = document.createElement('div');
        head.className = 'tour-tip__head';
        const count = document.createElement('p');
        count.className = 'tour-tip__count';
        count.textContent = (labels.step ?? '{0} / {1}').replace('{0}', shown.indexOf(index) + 1).replace('{1}', shown.length);
        head.append(count);
        if (news && labels.news) {
            // Ends the tour like "Skip"; enhanced navigation opens the news page.
            const all = document.createElement('a');
            all.className = 'tour-tip__link';
            all.href = '/news';
            all.textContent = labels.news;
            // A new tab (Ctrl/Cmd/Shift-click) leaves the tour running here.
            all.addEventListener('click', e => { if (!e.ctrlKey && !e.metaKey && !e.shiftKey) close(true); });
            head.append(all);
        }
        const title = document.createElement('p');
        title.className = 'tour-tip__title';
        title.id = 'tour-tip-title';
        title.textContent = step.title;
        const text = document.createElement('p');
        text.className = 'tour-tip__text';
        text.id = 'tour-tip-text';
        text.textContent = step.text;
        const actions = document.createElement('div');
        actions.className = 'tour-tip__actions';
        const skip = document.createElement('button');
        skip.type = 'button';
        skip.className = 'btn btn--quiet';
        skip.textContent = labels.skip;
        skip.addEventListener('click', () => close(true));
        const next = document.createElement('button');
        next.type = 'button';
        next.className = 'btn btn--primary';
        next.textContent = last ? labels.done : labels.next;
        next.addEventListener('click', () => (last ? close(true) : show(id, index + 1, news)));
        if (!last) actions.append(skip);
        actions.append(next);
        tip.append(head, title, text, actions);

        if (hidden(target)) {
            window.scrollTo({ top: 0, behavior: 'instant' });
        } else if (!isFixed(target)) {
            target.scrollIntoView({ block: 'center', behavior: reduced() ? 'instant' : 'smooth' });
        }
        place();
        next.focus({ preventScroll: true });
    };

    // ?tour=<id> starts a tour; a tour in progress resumes after its own navigation.
    // enhanced: called after an enhanced page load (not a full load such as F5 or Back
    // from another site, which ends a tour quietly like before).
    const check = enhanced => {
        const url = new URL(location.href);
        const requested = url.searchParams.get('tour');
        if (requested) {
            const news = url.searchParams.get('new') === '1';
            url.searchParams.delete('tour');
            url.searchParams.delete('new');
            history.replaceState(history.state, '', url.pathname + url.search + url.hash);
            close(false);
            seen = [];
            cached = null;
            show(requested, 0, news);
            return;
        }
        const saved = load();
        // Same page again (the person did what the step said, the form reloaded it): stay.
        if (saved && (navigating || (enhanced && saved.page === location.pathname))) {
            navigating = false;
            seen = Array.isArray(saved.seen) ? saved.seen : [];
            cached = Array.isArray(saved.steps) ? saved.steps : null;
            show(saved.id, saved.step, saved.news);
        } else if (current || saved) {
            close(false); // the person went elsewhere: end quietly, offer again later
        }
    };

    if (window.Blazor) Blazor.addEventListener('enhancedload', () => check(true));
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => check(false));
    else check(false);
})();
