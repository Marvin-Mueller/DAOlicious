// Filter sheet of the recipe list (wish 49k, docs/features/filter-counts.md;
// Components/UI/RecipeFinder.razor).
// 1. Live counts: while the person taps in the sheet, its fields go to the count endpoint
//    (same query string as the list) and every choice shows how many recipes it leaves;
//    the button says how many it will show. Without JS or offline the page's own counts stay.
// 2. "Filter zurücksetzen" clears every choice in the sheet in place (the order and "Zeigen" stay);
//    "Anzeigen" then shows the result. Without JS it is a link to the list without filters.
// 3. Closing the sheet without "Anzeigen" puts its switches and choices back.
// 4. The search row slides away while scrolling down the list and comes back on the first
//    scroll up (never while its field has focus or the sheet is open).
// Document-level listeners: they survive Blazor's enhanced navigation.
(() => {
    'use strict';

    const formOf = el => el instanceof Element ? el.closest('form[data-filter-form]') : null;
    const sheetOf = form => form?.querySelector('#filter-sheet');
    let timer;
    let asked = 0;

    const query = form => {
        const params = new URLSearchParams();
        for (const [key, value] of new FormData(form)) if (value !== '') params.append(key, value);
        return params.toString();
    };

    const label = (button, total) => {
        const d = button.dataset;
        if (total === null) return d.textPlain;
        if (total === 0) return d.textZero;
        return (total === 1 ? d.textOne : d.textOther).replace('{0}', total.toLocaleString(document.documentElement.lang || undefined));
    };

    const show = (form, counts) => {
        for (const el of form.querySelectorAll('[data-count]')) {
            const n = counts?.options?.[el.dataset.count];
            if (typeof n !== 'number') continue;
            el.textContent = n.toLocaleString(document.documentElement.lang || undefined);
            const choice = el.closest('label');
            const on = choice?.querySelector('input')?.checked ?? false;
            choice?.classList.toggle('is-none', n === 0 && !on);
        }
        const button = form.querySelector('[data-filter-apply]');
        if (button) button.textContent = label(button, typeof counts?.total === 'number' ? counts.total : null);
        const reset = form.querySelector('[data-filter-reset]');
        if (reset) reset.hidden = !anySet(form);
    };

    // "Zeigen: Passende · Alle" is a view, not a filter: reset leaves it (data-filter-keep).
    const choices = form => [...sheetOf(form)?.querySelectorAll('input') ?? []].filter(i => !i.closest('[data-filter-keep]'));
    const anySet = form => choices(form)
        .some(i => (i.type === 'radio' && i.checked && i.value !== '')
            || (i.type === 'checkbox' && i.checked)
            || (i.type !== 'radio' && i.type !== 'checkbox' && i.type !== 'hidden' && i.value.trim() !== ''));

    const refresh = async form => {
        const ask = ++asked;
        try {
            const response = await fetch(form.dataset.countUrl + '?' + query(form), { headers: { Accept: 'application/json' } });
            if (!response.ok) throw new Error(String(response.status));
            const counts = await response.json();
            if (ask === asked) show(form, counts);
        } catch {
            // Offline or failed: the numbers no longer match, so the button says only "Show".
            if (ask === asked) show(form, null);
        }
    };

    const schedule = form => {
        if (!form?.dataset.countUrl) return;
        clearTimeout(timer);
        timer = setTimeout(() => refresh(form), 200);
    };

    // "Abbrechen" (or closing the sheet any other way) puts the choices back as they were when
    // it opened: the live search sends the whole form, so a cancelled "Alle" must not ride along.
    let opened = null;
    let applying = false;
    const switches = form => [...sheetOf(form)?.querySelectorAll('input[type="radio"], input[type="checkbox"]') ?? []]
        .filter(i => !i.closest('.chip-input__chip'));
    document.addEventListener('submit', e => {
        if (formOf(e.target) === e.target) applying = true;
    }, true);
    document.addEventListener('toggle', e => {
        if (!(e.target instanceof Element) || e.target.id !== 'filter-sheet') return;
        const form = formOf(e.target);
        if (e.newState === 'open') {
            applying = false;
            opened = new Map(switches(form).map(i => [i, i.checked]));
            return;
        }
        if (applying || !opened) return;
        for (const [input, checked] of opened) if (input.isConnected) input.checked = checked;
        opened = null;
        schedule(form);
    }, true);

    // A choice in the sheet changed (chips, switches, a word under "Ich habe noch").
    document.addEventListener('change', e => {
        if (e.target instanceof Element && e.target.closest('#filter-sheet')) schedule(formOf(e.target));
    });
    // Words become chips without a change event (Enter, "+", tapping one away).
    document.addEventListener('click', e => {
        if (e.target instanceof Element && e.target.closest('#filter-sheet [data-chip-input]')) schedule(formOf(e.target));
    });
    document.addEventListener('keyup', e => {
        if (e.target instanceof Element && e.target.closest('#filter-sheet [data-chip-input]')) schedule(formOf(e.target));
    });

    document.addEventListener('click', e => {
        const reset = e.target instanceof Element ? e.target.closest('[data-filter-reset]') : null;
        const form = formOf(reset);
        if (!form) return;
        // Capture phase: Blazor's link handling must not navigate away from the open sheet.
        e.preventDefault();
        e.stopPropagation();
        for (const input of choices(form)) {
            if (input.type === 'radio') input.checked = input.value === '';
            else if (input.type === 'checkbox' && input.closest('.chip-input__chip')) input.closest('.chip-input__chip').remove();
            else if (input.type === 'checkbox') input.checked = false;
            else if (input.type !== 'hidden') input.value = '';
        }
        refresh(form);
    }, true);

    // The search row slides away on the way down the list and returns on the way up.
    const hideAfterPx = 240; // past the title and the row itself
    let lastY = window.scrollY;
    const away = 'finder--away';
    window.addEventListener('scroll', () => {
        const y = window.scrollY;
        const finder = document.querySelector('form[data-filter-form]');
        const delta = y - lastY;
        if (!finder || Math.abs(delta) < 6) return;
        lastY = y;
        let open = false;
        try { open = finder.querySelector('#filter-sheet')?.matches(':popover-open') ?? false; } catch { /* no popover support */ }
        const hide = delta > 0 && y > hideAfterPx && !finder.contains(document.activeElement) && !open;
        finder.classList.toggle(away, hide);
    }, { passive: true });
    // Keyboard focus never lands on a hidden row.
    document.addEventListener('focusin', e => formOf(e.target)?.classList.remove(away));
})();
