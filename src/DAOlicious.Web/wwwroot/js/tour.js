// Guided tours: a spotlight on one element plus a short text, step by step.
// Never blocking: the page stays usable, "Skip", Escape or navigating away end the
// tour, and nothing starts on its own. A tour starts from a link with ?tour=<id> (the
// query is removed again). Tours and labels come from the server in the reader's language
// (#dao-tours, News/Tours.cs). Steps point at elements marked data-tour="<target>"; a step
// whose element is missing or hidden is skipped. A step on another page navigates there
// first (enhanced navigation, no reload). Finished or skipped tours are remembered in the
// cookie dao-tours, so the server can mark them and stop offering the first-visit tour.
// "What's new" chains the tours of new features (?tour=a,b&neu=1); then every step also
// links to all news, so the changelog is one tap away.
(() => {
    const stateKey = 'dao-tour';
    const gap = 12;     // px between element and text box
    const margin = 12;  // px to the viewport edge
    let spot = null;
    let tip = null;
    let current = null; // { id, step, target, news }
    let navigating = false;

    const data = () => {
        try { return JSON.parse(document.getElementById('dao-tours')?.textContent || '{}'); }
        catch { return {}; }
    };
    const reduced = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    const save = s => { try { sessionStorage.setItem(stateKey, JSON.stringify(s)); } catch { /* private mode */ } };
    const load = () => { try { return JSON.parse(sessionStorage.getItem(stateKey) || 'null'); } catch { return null; } };
    const clear = () => { try { sessionStorage.removeItem(stateKey); } catch { /* private mode */ } };

    // Only ids of tours the server knows: the id comes from the URL.
    const known = id => {
        const { tours = {} } = data();
        return id.split(',').filter(t => Object.hasOwn(tours, t));
    };

    const remember = id => {
        const done = new Set((document.cookie.match(/(?:^|; )dao-tours=([^;]*)/)?.[1] ?? '').split('.').filter(Boolean));
        known(id).forEach(t => done.add(t));
        const secure = location.protocol === 'https:' ? '; Secure' : '';
        document.cookie = `dao-tours=${[...done].join('.')}; Path=/; Max-Age=34560000; SameSite=Lax${secure}`;
    };

    const visible = el => el.getClientRects().length > 0 && getComputedStyle(el).visibility !== 'hidden';
    const findTarget = name => [...document.querySelectorAll(`[data-tour="${CSS.escape(name)}"]`)].find(visible) ?? null;
    const isFixed = el => {
        for (let n = el; n && n !== document.body; n = n.parentElement) {
            const p = getComputedStyle(n).position;
            if (p === 'fixed' || p === 'sticky') return true;
        }
        return false;
    };

    const detach = () => {
        current = null;
        spot?.remove();
        tip?.remove();
        spot = tip = null;
    };

    const close = finished => {
        if (current && finished) remember(current.id);
        clear();
        detach();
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
        const steps = known(id).flatMap(t => tours[t]);
        if (!steps.length) { close(false); return; }

        // Skip steps whose element is not on this page (e.g. no recipes yet).
        for (; index < steps.length; index++) {
            const step = steps[index];
            if (step.path && step.path !== location.pathname) {
                save({ id, step: index, news });
                // Enhanced navigation patches <body> and drops our nodes; start fresh there.
                detach();
                navigating = true;
                Blazor.navigateTo(step.path);
                return;
            }
            const target = findTarget(step.target);
            if (target) { render(id, index, steps, target, labels, news); return; }
        }
        current = { id };
        close(true);
    };

    const render = (id, index, steps, target, labels, news) => {
        if (!tip?.isConnected || !spot?.isConnected) { detach(); build(); }
        current = { id, step: index, target, news };
        save({ id, step: index, news });
        // Steps that can still be shown: on another page, or with their element here.
        const available = (s, i) => i === index || (s.path && s.path !== location.pathname) || findTarget(s.target);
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
            all.href = '/neuigkeiten';
            all.textContent = labels.news;
            // A modified click opens a new tab and keeps this one; otherwise navigate here,
            // because close() removes the link before its default action would run.
            all.addEventListener('click', e => {
                if (e.ctrlKey || e.metaKey || e.shiftKey || e.button === 1) { setTimeout(() => close(true)); return; }
                e.preventDefault();
                close(true);
                Blazor.navigateTo(all.getAttribute('href'));
            });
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

        if (!isFixed(target)) {
            target.scrollIntoView({ block: 'center', behavior: reduced() ? 'instant' : 'smooth' });
        }
        place();
        next.focus({ preventScroll: true });
    };

    // ?tour=<id> starts a tour; a tour in progress resumes after its own navigation.
    const check = () => {
        const url = new URL(location.href);
        const requested = url.searchParams.get('tour');
        if (requested) {
            const news = url.searchParams.get('neu') === '1';
            url.searchParams.delete('tour');
            url.searchParams.delete('neu');
            history.replaceState(history.state, '', url.pathname + url.search + url.hash);
            close(false);
            show(requested, 0, news);
            return;
        }
        const saved = load();
        if (saved && navigating) {
            navigating = false;
            show(saved.id, saved.step, saved.news);
        } else if (current || saved) {
            close(false); // the person went elsewhere: end quietly, offer again later
        }
    };

    if (window.Blazor) Blazor.addEventListener('enhancedload', check);
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', check);
    else check();
})();
