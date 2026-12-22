// Recipe form rows (RecipeDraftFields.razor): "+" adds a row, "×" removes one, and pasting several
// lines into a row spreads them over rows of their own. Names stay "<prefix>Rows[0..n]" without
// gaps, because the form binding stops at the first missing index. Delegated, so it survives
// Blazor's enhanced navigation.
(() => {
    const renumber = list => [...list.children].forEach((row, i) => {
        row.querySelector('[data-row-field]').name = `${list.dataset.name}[${i}]`;
    });

    const addAfter = (row, text = '') => {
        const copy = row.cloneNode(true);
        const field = copy.querySelector('[data-row-field]');
        field.value = text;
        field.removeAttribute('placeholder');
        row.after(copy);
        return copy;
    };

    // With script "+" adds rows, so the empty row kept for adding without script goes.
    const reveal = () => {
        document.querySelectorAll('[data-row-add][hidden], [data-row-remove][hidden]').forEach(el => { el.hidden = false; });
        document.querySelectorAll('[data-rows-list]:not([data-rows-ready])').forEach(list => {
            list.dataset.rowsReady = '';
            const last = list.lastElementChild;
            if (list.children.length > 1 && last.querySelector('[data-row-field]').value.trim() === '') last.remove();
        });
    };

    document.addEventListener('click', e => {
        const add = e.target.closest?.('[data-row-add]');
        const remove = e.target.closest?.('[data-row-remove]');
        if (add) {
            const list = add.closest('[data-rows]').querySelector('[data-rows-list]');
            const row = addAfter(list.lastElementChild);
            renumber(list);
            row.querySelector('[data-row-field]').focus();
        } else if (remove) {
            const list = remove.closest('[data-rows-list]');
            const row = remove.closest('li');
            if (list.children.length > 1) row.remove(); else row.querySelector('[data-row-field]').value = '';
            renumber(list);
            list.lastElementChild.querySelector('[data-row-field]').focus();
        }
    });

    // Enter in an ingredient row starts the next ingredient instead of sending the form.
    document.addEventListener('keydown', e => {
        const field = e.target.closest?.('[data-rows] input[data-row-field]');
        if (!field || e.key !== 'Enter' || e.isComposing) return;
        e.preventDefault();
        const row = field.closest('li');
        const next = row.nextElementSibling ?? addAfter(row);
        renumber(field.closest('[data-rows-list]'));
        next.querySelector('[data-row-field]').focus();
    });

    document.addEventListener('paste', e => {
        const field = e.target.closest?.('[data-rows] [data-row-field]');
        const text = e.clipboardData?.getData('text/plain') ?? '';
        if (!field || !text.includes('\n')) return;
        e.preventDefault();
        const lines = text.split(/\r?\n/).map(l => l.trim()).filter(l => l.length > 0);
        // An empty row takes the first line; a filled one keeps its text and the lines follow it.
        if (field.value.trim() === '' && lines.length > 0) field.value = lines.shift();
        let row = field.closest('li');
        lines.forEach(line => { row = addAfter(row, line); });
        renumber(field.closest('[data-rows-list]'));
    });

    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', reveal);
    reveal();
})();
