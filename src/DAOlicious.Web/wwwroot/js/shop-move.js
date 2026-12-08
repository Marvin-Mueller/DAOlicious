// "Move to another aisle" on the shopping list (Components/UI/ShopMoveAisle.razor): the small
// button next to a line opens the one shared sheet; this fills in which line it is about and
// marks the department the line sits in now. Delegated, so it survives enhanced re-renders.
(() => {
    document.addEventListener('click', e => {
        const opener = e.target.closest?.('[data-move-key]');
        const sheet = opener ? document.getElementById(opener.getAttribute('popovertarget')) : null;
        if (!sheet) return;

        sheet.querySelectorAll('input[data-move-key]').forEach(key => { key.value = opener.dataset.moveKey; });
        const title = sheet.querySelector('[data-move-title]');
        if (title) title.textContent = title.dataset.moveTitle.replace('{0}', opener.dataset.moveName ?? '');
        const current = opener.dataset.moveDepartment || 'other';
        sheet.querySelectorAll('[data-department]').forEach(option => {
            const here = option.dataset.department === current;
            if (here) option.setAttribute('aria-current', 'true');
            else option.removeAttribute('aria-current');
        });

        // A department remembered for this item: name it and offer to forget it.
        const forget = sheet.querySelector('[data-move-forget]');
        const remembered = opener.dataset.moveRemembered;
        const label = remembered ? sheet.querySelector(`[data-department="${CSS.escape(remembered)}"] span`) : null;
        if (forget) {
            forget.hidden = !label;
            const hint = forget.querySelector('[data-move-remembered]');
            if (hint && label) hint.textContent = hint.dataset.moveRemembered.replace('{0}', label.textContent);
        }
    });
})();
