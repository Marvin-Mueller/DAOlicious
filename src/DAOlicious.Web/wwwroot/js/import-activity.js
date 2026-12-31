// While a recipe is being added (ImportActivity.cs): the round button's ring on every page, and the
// recipe taking shape on its own page. Asks only while something runs and the page is in view.
(() => {
    if (!window.Blazor) return;
    const everyMs = 2000;
    const tickMs = 500; // long enough to be read as done
    const finishMs = 1100; // the verdict is seen before the recipe takes the page
    const foodMs = 70; // from one food to the next while the check runs over them
    const checkMs = 900; // all foods together, however many
    const arriveMs = 900; // foods that came with the end are seen before the check runs over them
    const path = '/import/activity';
    const closingMs = 350; // the message grows out once the ring has closed
    let timer;
    let asking = false;
    let held = null; // the ring as last shown

    const ring = () => document.querySelector('.scan-btn[data-import="adding"]');
    const forming = () => document.querySelector('[data-forming-job]');
    const still = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    const get = async address => {
        try {
            const answer = await fetch(address, { cache: 'no-store' });
            return (answer.ok || answer.status === 404) && !answer.redirected ? answer : null;
        } catch { return null; } // offline: asked again
    };

    const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));

    // The substitute in the place of its original: its picture and name, or its name alone.
    const swapFood = (food, found, sprite) => {
        food.classList.toggle('forming__food--plain', !found.icon);
        food.querySelector('.amount-line__icon')?.remove();
        food.querySelector('span').textContent = found.swap;
        if (!found.icon) return;
        const icon = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
        icon.setAttribute('class', 'amount-line__icon');
        icon.setAttribute('aria-hidden', 'true');
        icon.append(document.createElementNS('http://www.w3.org/2000/svg', 'use'));
        icon.firstChild.setAttribute('href', `${sprite}#${found.icon}`);
        food.prepend(icon);
    };

    // The check runs over the foods. Everything is known already; a flag without a line (no list
    // at all) or a flagged line that is not on the page (a translated recipe) would make the others
    // look safe, so then the check passes none of them.
    const check = async (page, flagged) => {
        if (!flagged) return;
        const list = page.querySelector('.forming__foods');
        const foods = [...list?.querySelectorAll('[data-line]') ?? []];
        const found = new Map(flagged.map(f => [f.line, f]));
        if (!foods.length || [...found.keys()].some(line => !foods.some(food => food.dataset.line === line))) return;
        const step = still() ? 0 : Math.min(foodMs, checkMs / foods.length);
        for (const food of foods) {
            const mark = found.get(food.dataset.line);
            food.classList.add('forming__food--checked');
            if (mark) food.classList.add(`forming__food--${mark.tone}`);
            if (mark?.swap) {
                swapFood(food, mark, list.dataset.sprite);
                food.classList.add('forming__food--swapped');
            }
            if (mark) {
                const word = document.createElement('span'); // the mark in words, for screen readers
                word.className = 'visually-hidden';
                word.textContent = ` ${list.dataset[mark.tone]}`;
                food.append(word);
            }
            if (step) await sleep(step);
        }
    };

    // Read and rated between two questions: the foods come first, so that there is something to check.
    const catchUp = async page => {
        if (page.querySelector('[data-line]')) return;
        const answer = await get(`${path}/${page.dataset.formingJob}/forming`);
        const known = answer?.ok && new DOMParser().parseFromString(await answer.text(), 'text/html').querySelector('.forming');
        if (!known?.querySelector('[data-line]')) return;
        page.querySelector('.forming')?.replaceWith(known);
        if (!still()) await sleep(arriveMs);
    };

    // The ring around the photo closes and the verdict lights up: the moment it is there.
    const finish = async (page, verdict) => {
        if (verdict) {
            await catchUp(page);
            await check(page, verdict.foods);
        }
        const light = page.querySelector('[data-forming-verdict]');
        if (verdict && light) {
            light.classList.remove('forming__fact--checking');
            light.classList.add(`verdict--${verdict.tone}`, 'forming__fact--known');
            light.querySelector('[data-forming-verdict-label]').textContent = verdict.label;
        }
        page.querySelector('.forming')?.classList.add('forming--done');
        await sleep(verdict ? finishMs : tickMs);
    };

    // The page of the import: rendered again only when there is something new to show.
    const askForming = async page => {
        const answer = await get(`${path}/${page.dataset.formingJob}`);
        if (!answer) return;
        // Forgotten in a restart: the page says so once it is rendered again.
        const { stage, done, verdict } = answer.ok ? await answer.json() : { stage: 'lost' };
        if (!page.isConnected || page !== forming() || stage === page.dataset.formingStage) return;
        const added = done && stage.startsWith('Succeeded');
        if (added) await finish(page, verdict);
        if (!page.isConnected || page !== forming()) return;
        if (added) window.dao.landing = true; // js/page-motion.js: the finished recipe takes its place
        Blazor.navigateTo(location.pathname + location.search, { replaceHistoryEntry: true });
    };

    // The ring closes and becomes a tick, then the button is itself again.
    const close = async button => {
        if (still()) return;
        button.classList.add('scan-btn--done');
        await Promise.allSettled(button.getAnimations({ subtree: true })
            .filter(a => a.effect?.getTiming().iterations !== Infinity).map(a => a.finished));
        await sleep(tickMs);
    };

    const dismiss = () => document.querySelectorAll('.notice--client[data-import-ended]').forEach(el => window.dao.dismissNotice(el));

    // From a ring to what comes after it. Another page may have come meanwhile, with its own button.
    // Only the message of a success closes the ring: one that failed or got lost added nothing.
    const settle = async (button, next, ended) => {
        held = null;
        if (ended?.matches('.notice--success')) await close(button);
        if (button.isConnected) button.replaceWith(next);
    };

    const askRing = async button => {
        const answer = await get(path);
        if (!answer?.ok) return;
        const now = new DOMParser().parseFromString(await answer.text(), 'text/html');
        const next = now.querySelector('.scan-btn');
        const ended = now.querySelector('[data-import-ended]');
        if (next && button.isConnected && button === ring()) {
            if (next.dataset.import !== 'adding') void settle(button, next, ended);
            else if (next.href !== button.href) button.replaceWith(next);
        }
        if (ended) {
            if (!still()) await sleep(closingMs);
            ended.classList.add('notice--client', 'import-ended--grown');
            ended.querySelector('a')?.addEventListener('click', dismiss);
            window.dao.showNotice(ended, null, true);
        }
    };

    // A page rendered in between (js/app.js refreshes it when the household's data changes) can
    // bring the end before this script asked: it is shown the same way.
    const loaded = () => {
        // Where the message leads: it has done its work.
        if (document.querySelector('.status-page')) dismiss();
        const button = document.querySelector('.scan-btn');
        if (held && button && button.dataset.import !== 'adding' && !document.querySelector('.status-page')) {
            const ended = document.querySelector('[data-import-ended]');
            ended?.classList.add('import-ended--grown');
            const shown = held;
            button.replaceWith(shown);
            void settle(shown, button, ended);
        }
        held = null;
        arm();
    };

    const arm = () => {
        clearTimeout(timer);
        if (!forming() && !ring()) return;
        held = ring()?.cloneNode(true) ?? null;
        timer = setTimeout(async () => {
            if (!asking && document.visibilityState === 'visible') {
                asking = true;
                try {
                    const page = forming();
                    const button = ring();
                    if (page) await askForming(page); else if (button) await askRing(button);
                } finally { asking = false; }
            }
            arm();
        }, everyMs);
    };

    Blazor.addEventListener('enhancedload', loaded);
    arm();
})();
