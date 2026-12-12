// Ticked-off ingredients on the recipe page, shared with the cooking mode (js/cooking.js):
// both keep the line indexes in sessionStorage under "dao-cook-checks:<recipe id>", so what
// was ticked on one shows on the other until the browser session ends. Without script (or
// storage) the checkboxes still work, just only on screen.
// "Untick all" ([data-checks-reset], ChecksReset.razor) clears a recipe's ticks on both pages
// and is shown only while something is ticked; "dao-checks-changed" keeps both scripts in step.
(() => {
    const storageKey = id => `dao-cook-checks:${id}`;
    const readId = id => { try { return new Set(JSON.parse(sessionStorage.getItem(storageKey(id)) ?? '[]')); } catch { return new Set(); } };
    const read = list => readId(list.dataset.checks);

    const apply = () => {
        for (const list of document.querySelectorAll('[data-checks]')) {
            const done = read(list);
            for (const box of list.querySelectorAll('[data-check-key]')) box.checked = done.has(box.dataset.checkKey);
        }
        for (const reset of document.querySelectorAll('[data-checks-reset]')) reset.hidden = readId(reset.dataset.checksReset).size === 0;
        // "3 of 8 ready" (ChecksProgress.razor): ticked lines of the list out of all its lines.
        for (const progress of document.querySelectorAll('[data-checks-progress]')) {
            const list = document.querySelector(`[data-checks="${CSS.escape(progress.dataset.checksProgress)}"]`);
            const boxes = list ? [...list.querySelectorAll('[data-check-key]')] : [];
            const done = boxes.filter(b => b.checked).length;
            progress.hidden = done === 0;
            const count = progress.querySelector('.checks-progress__count');
            if (count) count.textContent = (progress.dataset.text ?? '{0}/{1}').replace('{0}', done).replace('{1}', boxes.length);
        }
    };

    document.addEventListener('change', e => {
        const box = e.target.closest?.('[data-check-key]');
        const list = box?.closest('[data-checks]');
        if (!list) return;
        const done = read(list);
        if (box.checked) done.add(box.dataset.checkKey);
        else done.delete(box.dataset.checkKey);
        try { sessionStorage.setItem(storageKey(list.dataset.checks), JSON.stringify([...done])); } catch { /* blocked: on screen only */ }
        apply();
    });

    document.addEventListener('click', e => {
        const reset = e.target.closest?.('[data-checks-reset]');
        if (!reset) return;
        try { sessionStorage.removeItem(storageKey(reset.dataset.checksReset)); } catch { /* blocked: nothing kept */ }
        // Without storage the boxes on screen are the only state: clear them too.
        for (const box of document.querySelectorAll(`[data-checks="${CSS.escape(reset.dataset.checksReset)}"] [data-check-key]`)) box.checked = false;
        // Keep focus on the list instead of losing it with the button that hides now.
        const first = reset.closest('section, aside, li')?.querySelector('[data-checks] input, [data-cook-check]');
        document.dispatchEvent(new CustomEvent('dao-checks-changed'));
        first?.focus({ preventScroll: true });
    });

    document.addEventListener('dao-checks-changed', apply);
    window.addEventListener('pageshow', apply);
    window.Blazor?.addEventListener('enhancedload', apply);
    document.addEventListener('dao-swapped', apply); // the other text swapped in (js/version-swap.js)
    apply();
})();
