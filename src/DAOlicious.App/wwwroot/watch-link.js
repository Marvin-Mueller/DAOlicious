// Cooking mode on the Apple Watch: tells the device which recipe, step and timers this page has,
// as the page shows them (with substitutes and scaled amounts), and does what was tapped on the
// watch. Watch/WatchLink.cs is the other end.
(() => {
    const root = () => document.querySelector('[data-cook]');
    const steps = () => [...(root()?.querySelectorAll('[data-step]') ?? [])];
    const current = () => Math.max(0, steps().findIndex(step => step.classList.contains('is-current')));
    let device = null;

    // Words only for screen readers stay in: they say what an icon says on the page. The page keeps
    // neighbouring elements apart with CSS, plain text needs a space there, but none before punctuation.
    const words = element => {
        if (!element) return '';
        const copy = element.cloneNode(true);
        copy.querySelectorAll('svg, button').forEach(part => part.remove());
        copy.querySelectorAll('*').forEach(part => { part.before(' '); part.after(' '); });
        return copy.textContent.replace(/\s+/g, ' ').replace(/ (?=[.,;:!?)\]])/g, '').replace(/([([]) /g, '$1').trim();
    };

    const lineOf = item => {
        const note = item.querySelector('.shop-item__note');
        const parts = [item.querySelector('.amount-line__qty'), item.querySelector('.shop-item__name')];
        return {
            text: parts.map(words).filter(Boolean).join(' '),
            note: note ? words(note) : null,
            warn: note?.classList.contains('shop-item__note--warn') ?? false,
        };
    };

    const textOf = step => {
        const text = step.querySelector('.cook-step__text');
        if (!text) return '';
        // A time in the text is a button, and part of the sentence.
        const copy = text.cloneNode(true);
        copy.querySelectorAll('[data-timer]').forEach(chip => chip.replaceWith(` ${words(chip)} `));
        // A substitute that opens its sheet is a button here, and words of the sentence there.
        copy.querySelectorAll('.adapted-open').forEach(open => open.replaceWith(...open.childNodes));
        // "Cream → coconut milk", as the page shows it; spelled out it would break the sentence.
        copy.querySelectorAll('.adapted__arrow').forEach(arrow => {
            arrow.parentElement.querySelector('.visually-hidden')?.remove();
            arrow.replaceWith('→ ');
        });
        return words(copy);
    };

    const stepOf = step => ({
        label: words(step.querySelector('.cook-step__label')),
        text: textOf(step),
        note: words(step.querySelector('.cook-step__note')) || null,
        times: [...step.querySelectorAll('[data-timer]')].map(chip => ({
            text: words(chip), label: chip.dataset.label ?? words(chip), spoken: chip.getAttribute('aria-label') ?? words(chip),
        })),
        lines: [...step.querySelectorAll('.cook-step__list .shop-item')].map(lineOf),
    });

    const cooking = () => {
        const cook = root();
        return cook && {
            recipe: cook.dataset.cook, title: words(cook.querySelector('.cook__title')), step: current(), steps: steps().map(stepOf),
        };
    };

    const tell = (method, value) => {
        device?.invokeMethodAsync(method, value && JSON.stringify(value)).catch(() => { /* the page is being closed */ });
    };
    const tellCooking = () => { tell('ShowCooking', cooking()); };
    const tellTimers = list => { tell('ShowTimers', list.map(({ id, label, end, url }) => ({ id, label, end, url }))); };

    document.addEventListener('dao-cook-step', tellCooking);
    window.addEventListener('hashchange', tellCooking); // a tapped notification opens a step without the event
    document.addEventListener('dao-timers-changed', e => { tellTimers(e.detail); });

    // Timers are shared by all recipes, and "Step 2: 10 minutes" is in more than one.
    const isOf = (recipe, timer) => {
        const [page, id] = new URL(timer.url ?? '', location.origin).pathname.split('/').slice(1);
        return page === 'recipe' && decodeURIComponent(id ?? '') === recipe;
    };

    // Each returns false when this page cannot do it; then the next one is asked.
    const commands = {
        step({ recipe, step }) {
            if (root()?.dataset.cook !== recipe) return false;
            window.daoCook.go(step - current());
            return true;
        },
        start({ recipe, step, time }) {
            const chip = root()?.dataset.cook === recipe && steps()[step]?.querySelectorAll('[data-timer]')[time];
            if (!chip) return false;
            const label = chip.dataset.label;
            // Tapped twice, or already started on the phone.
            if (window.daoCook.timers().some(timer => timer.label === label && isOf(recipe, timer) && Date.now() < timer.end)) return true;
            window.daoCook.startTimer({ seconds: Number(chip.dataset.timer), label, step: steps()[step].id, chip });
            return true;
        },
        plus: ({ id }) => change(id, () => { window.daoCook.extendTimer(id, 60); }),
        stop: ({ id }) => change(id, () => { window.daoCook.removeTimer(id); }),
    };

    const change = (id, how) => {
        if (!window.daoCook.timers().some(timer => timer.id === id)) return false;
        how();
        window.daoTimerHero?.render();
        return true;
    };

    window.daoWatch = {
        connect(page) {
            device = page;
            if (root()) tellCooking();
            tellTimers(window.daoCook.timers());
        },
        run(json) {
            const command = JSON.parse(json);
            return commands[command.kind]?.(command) ?? false;
        },
    };
})();
