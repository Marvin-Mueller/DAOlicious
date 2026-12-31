// Recipe form rows (RecipeDraftFields.razor): "+" adds a row, "×" removes one, Enter starts a new
// row right below (with Shift too: a step keeps no line breaks, it is one line), and pasting several lines into
// a row spreads them over rows of their own. The grip moves a row: by drag (js/pages/reorder.js),
// by arrow keys, or by a tap on it and one on another row's grip. Names stay "<prefix>Rows[0..n]" without gaps, because
// the form binding stops at the first missing index; the spoken names ("Zutat 2") follow the
// position. Delegated, so it survives Blazor's enhanced navigation.
(() => {
    const renumber = list => [...list.children].forEach((row, i) => {
        const field = row.querySelector('[data-row-field]');
        const label = list.dataset.label.replace('{0}', i + 1);
        field.name = `${list.dataset.name}[${i}]`;
        field.setAttribute('aria-label', label);
        row.querySelector('[data-row-remove]')?.setAttribute('aria-label', list.dataset.removeLabel.replace('{0}', label));
        row.querySelector('[data-reorder-grip]')?.setAttribute('aria-label', list.dataset.moveLabel.replace('{0}', label));
    });

    const addAfter = (row, text = '') => {
        const copy = row.cloneNode(true);
        const field = copy.querySelector('[data-row-field]');
        field.value = text;
        field.removeAttribute('placeholder');
        field.removeAttribute('aria-describedby');
        copy.querySelector('[data-reorder-grip]')?.setAttribute('aria-pressed', 'false');
        row.after(copy);
        return copy;
    };

    // Moves a row to another one's place; the focus goes with it, so a screen reader says the
    // row's new number.
    const moveTo = (row, target) => {
        const list = row.parentElement;
        const down = row.compareDocumentPosition(target) & Node.DOCUMENT_POSITION_FOLLOWING;
        if (down) target.after(row); else target.before(row);
        renumber(list);
        row.querySelector('[data-reorder-grip]').focus();
    };
    // A tap on a grip picks the row up, a tap on another grip puts it there.
    const tapGrip = grip => {
        const held = grip.closest('[data-rows-list]').querySelector('[data-reorder-grip][aria-pressed="true"]');
        held?.setAttribute('aria-pressed', 'false');
        if (!held) grip.setAttribute('aria-pressed', 'true');
        else if (held !== grip) moveTo(held.closest('li'), grip.closest('li'));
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
        const grip = e.target.closest?.('[data-rows] [data-reorder-grip]');
        if (grip) { tapGrip(grip); return; }
        if (add) {
            const list = add.closest('[data-rows]').querySelector('[data-rows-list]');
            const row = addAfter(list.lastElementChild);
            renumber(list);
            row.querySelector('[data-row-field]').focus();
        } else if (remove) {
            // Focus stays where the person is: on the "×" of the row that moved into the place,
            // without scrolling and without opening the keyboard.
            const list = remove.closest('[data-rows-list]');
            const row = remove.closest('li');
            let stay = row;
            if (list.children.length > 1) {
                stay = row.nextElementSibling ?? row.previousElementSibling;
                row.remove();
            } else {
                row.querySelector('[data-row-field]').value = '';
            }
            renumber(list);
            stay.querySelector('[data-row-remove]').focus({ preventScroll: true });
        }
    });

    // "Show all" on the check page hides itself: the focus goes to what it brought, without a keyboard opening.
    document.addEventListener('change', e => {
        const first = e.target.closest?.('.draft-all') && e.target.form?.querySelector(':scope > .field');
        if (!first) return;
        first.tabIndex = -1;
        first.focus();
    });

    document.addEventListener('dao:reordered', e => {
        const list = e.target.closest('[data-rows-list]');
        if (!list) return;
        list.querySelectorAll('[data-reorder-grip]').forEach(grip => grip.setAttribute('aria-pressed', 'false'));
        renumber(list);
    });

    document.addEventListener('keydown', e => {
        const grip = e.target.closest?.('[data-rows] [data-reorder-grip]');
        const step = { ArrowUp: 'previousElementSibling', ArrowDown: 'nextElementSibling' }[e.key];
        if (!grip || !step) return;
        e.preventDefault(); // the page would scroll
        const row = grip.closest('li');
        if (row[step]) moveTo(row, row[step]);
    });

    document.addEventListener('keydown', e => {
        const field = e.target.closest?.('[data-rows] [data-row-field]');
        if (!field || e.key !== 'Enter' || e.isComposing) return;
        e.preventDefault();
        const row = field.closest('li');
        const next = row.nextElementSibling;
        const target = next && next.querySelector('[data-row-field]').value.trim() === '' ? next : addAfter(row);
        renumber(field.closest('[data-rows-list]'));
        target.querySelector('[data-row-field]').focus();
    });

    document.addEventListener('paste', e => {
        const field = e.target.closest?.('[data-rows] [data-row-field]');
        const text = e.clipboardData?.getData('text/plain') ?? '';
        if (!field) return;
        const lines = text.split(/\r?\n/).map(l => l.trim()).filter(l => l.length > 0);
        // One line (even with a trailing break) goes in at the cursor like any paste, trimmed.
        if (lines.length < 2) {
            if (!text.includes('\n')) return;
            e.preventDefault();
            field.setRangeText(lines[0] ?? '', field.selectionStart, field.selectionEnd, 'end');
            return;
        }
        e.preventDefault();
        // What was selected is replaced; an empty row then takes the first line, a filled one
        // keeps its text and the lines follow it.
        field.setRangeText('', field.selectionStart, field.selectionEnd, 'end');
        if (field.value.trim() === '') field.value = lines.shift();
        let row = field.closest('li');
        lines.forEach(line => { row = addAfter(row, line); });
        renumber(field.closest('[data-rows-list]'));
    });

    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', reveal);
    reveal();
})();
