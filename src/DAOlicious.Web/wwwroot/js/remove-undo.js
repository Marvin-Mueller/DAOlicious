// Removing with undo instead of a question (docs/features/redesign.md): a form marked data-removable takes its
// row (SwipeRemove.razor, [data-remove-row]) off the page at the tap or swipe and offers
// "Rückgängig" for as long as the toast stays. data-removable names the field with the row's id.
// Both go through the device's outbox (js/outbox.js) to the same address, "removed" says which:
// they work without a connection, stay in order, and only the last word per row is sent. The page
// follows from the server once it is through (the day's sums, "+" on an empty evening);
// data-removable-drop names the query keys whose toast must not come back with that.
// Without this script the form posts as usual.
(() => {
    const outbox = window.dao.outbox;
    const text = key => document.getElementById('dao-texts')?.dataset[key] ?? '';
    const pathOf = form => new URL(form.getAttribute('action'), location.href).pathname;
    const forms = () => [...document.querySelectorAll('form[data-removable]')];
    const dropOf = form => (form.dataset.removableDrop ?? '').split(' ').filter(Boolean);
    // Where something was removed: { page, drop } by path. The last row takes its form along, and
    // the page still has to follow when the undo is through.
    const removedHere = new Map();
    // By id each time: a re-render patches rows by position, so an element can become its neighbour's.
    const rowOf = id => document.querySelector(`[data-remove-row="${CSS.escape(id)}"]`)?.closest('li');

    const hide = (row, how) => {
        row.style.setProperty('--row-height', `${row.offsetHeight}px`);
        row.removeAttribute('data-restored');
        row.setAttribute('data-removed', how);
    };
    const show = row => {
        if (!row?.hasAttribute('data-removed')) return;
        row.removeAttribute('data-removed');
        row.setAttribute('data-restored', '');
        row.addEventListener('animationend', () => {
            row.removeAttribute('data-restored');
            focusRestored();
        }, { once: true });
    };

    const focusIn = row => row?.querySelector('a[href], button:not([tabindex="-1"])')?.focus({ preventScroll: true });
    // The keyboard goes on at a neighbour instead of the top of the page.
    const moveFocus = row => {
        if (row.contains(document.activeElement)) focusIn(row.nextElementSibling ?? row.previousElementSibling);
    };
    // After an undo it goes on at the row, which may only come back with the next re-render.
    let restored = null;
    const focusRestored = () => {
        const row = restored ? rowOf(restored) : null;
        if (!row || row.hasAttribute('data-removed')) return;
        restored = null;
        if (document.activeElement === document.body) focusIn(row);
    };

    const offerUndo = undo => {
        const el = document.createElement('div');
        el.className = 'notice notice--success notice--toast notice--undo notice--client';
        el.setAttribute('role', 'status');
        const body = document.createElement('div');
        body.className = 'notice__body';
        const words = document.createElement('span');
        words.textContent = text('textRemoved');
        const action = document.createElement('div');
        action.className = 'notice__action';
        const button = document.createElement('button');
        button.type = 'button';
        button.className = 'btn btn--quiet';
        button.textContent = text('textUndo');
        button.addEventListener('click', () => { if (undo()) window.dao.dismissNotice(el); });
        action.append(button);
        body.append(words, action);
        const icon = document.querySelector('#dao-texts > template[data-icon="check"]')?.content.cloneNode(true);
        el.append(...(icon ? [icon] : []), body);
        window.dao.showNotice(el);
    };

    // Window, capture phase: before js/app.js marks the form busy and before Blazor posts it.
    window.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.matches('[data-removable]')) return;
        const fields = [...new FormData(form)].filter(([name]) => name !== '__RequestVerificationToken');
        if (e.submitter?.name) fields.push([e.submitter.name, e.submitter.value]);
        const id = fields.find(([name]) => name === form.dataset.removable)?.[1];
        const row = id ? rowOf(id) : null;
        const path = pathOf(form);
        const say = removed => outbox.add({ path, key: id, fields: [...fields, ['removed', String(removed)]] });
        if (!row || !say(true)) return; // nothing to take away, or the browser keeps nothing: a plain post
        e.preventDefault();
        e.stopImmediatePropagation();
        restored = null;
        removedHere.set(path, { page: location.pathname, drop: dropOf(form) });
        try { (e.submitter ?? form).closest('[popover]:popover-open')?.hidePopover(); } catch { /* no popover support */ }
        moveFocus(row);
        hide(row, 'now');
        offerUndo(() => {
            if (!say(false)) return false;
            restored = id;
            show(rowOf(id));
            return true;
        });
    }, true);

    // A page from before the removal arrived (stored on the device, or rendered meanwhile).
    const hideWaiting = () => {
        const paths = new Set(forms().map(pathOf));
        if (paths.size === 0) return;
        for (const entry of outbox.list()) {
            if (!paths.has(entry.path) || !entry.fields.some(([name, value]) => name === 'removed' && value === 'true')) continue;
            const row = rowOf(entry.key);
            if (row && !row.hasAttribute('data-removed')) hide(row, 'before');
        }
    };

    window.addEventListener('dao:synced', e => {
        const path = e.detail.paths.find(p => removedHere.get(p)?.page === location.pathname);
        const form = forms().find(f => e.detail.paths.includes(pathOf(f)));
        if (!path && !form) return;
        e.preventDefault();
        window.dao.refresh(path ? removedHere.get(path).drop : dropOf(form));
    });
    // A form whose button is gone afterwards names where the keyboard goes on.
    let after = null;
    document.addEventListener('submit', e => { after = e.target.dataset.focusAfter ?? after; });
    window.Blazor?.addEventListener('enhancedload', () => {
        hideWaiting();
        focusRestored();
        if (after && document.activeElement === document.body) document.getElementById(after)?.focus({ preventScroll: true });
        after = null;
    });
    hideWaiting();
})();
