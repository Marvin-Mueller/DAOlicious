// Ticked-off ingredients on the recipe page, shared with the cooking mode (js/cooking.js):
// both keep the line indexes in sessionStorage under "dao-cook-checks:<recipe id>", so what
// was ticked on one shows on the other until the browser session ends. Without script (or
// storage) the checkboxes still work, just only on screen.
(() => {
    const key = list => `dao-cook-checks:${list.dataset.checks}`;
    const read = list => { try { return new Set(JSON.parse(sessionStorage.getItem(key(list)) ?? '[]')); } catch { return new Set(); } };

    const apply = () => {
        for (const list of document.querySelectorAll('[data-checks]')) {
            const done = read(list);
            for (const box of list.querySelectorAll('[data-check-key]')) box.checked = done.has(box.dataset.checkKey);
        }
    };

    document.addEventListener('change', e => {
        const box = e.target.closest?.('[data-check-key]');
        const list = box?.closest('[data-checks]');
        if (!list) return;
        const done = read(list);
        if (box.checked) done.add(box.dataset.checkKey);
        else done.delete(box.dataset.checkKey);
        try { sessionStorage.setItem(key(list), JSON.stringify([...done])); } catch { /* blocked: on screen only */ }
    });

    window.addEventListener('pageshow', apply);
    window.Blazor?.addEventListener('enhancedload', apply);
    apply();
})();
