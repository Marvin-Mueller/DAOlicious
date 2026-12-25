// Settings sheets inside one form (PersonSettings.razor): a sheet's fields stay
// in the form while it is closed, so one "Speichern" keeps every change.
// - A row whose sheet holds unsaved changes says so once the sheet closes (SettingsRow Changed),
//   so a tick never looks like it did nothing.
// - A field the browser finds invalid on submit sits in a closed popover it cannot focus, and the
//   submit would fail without a word: the first such field's sheet opens, so the browser can show
//   its message there.
// - "Person hinzufügen" (and "Speichern" on the welcome page) with nothing chosen opens the question below it instead of saving; the
//   answer or a choice goes on (ProfileEndpoints asks the same without script).
// Delegated on document, so it survives enhanced re-renders.
(() => {
    const differs = field => {
        if (field instanceof HTMLInputElement) {
            if (field.type === 'hidden') return false;
            if (field.type === 'checkbox' || field.type === 'radio') return field.checked !== field.defaultChecked;
            return field.value !== field.defaultValue;
        }
        if (field instanceof HTMLSelectElement) return [...field.options].some(o => o.selected !== o.defaultSelected);
        if (field instanceof HTMLTextAreaElement) return field.value !== field.defaultValue;
        return false;
    };

    // As the server cleans them (TasteRule.Clean): a lone letter or comma is no word.
    const words = values => values.flatMap(v => v.split(/[,;\n]/)).filter(w => w.trim().length >= 2);

    // The same rule as IntoleranceSettings.HasRestrictions, on what the form would send.
    const restricted = form => {
        const sent = new FormData(form);
        return ['histamine', 'lactose', 'lowFodmap', 'avoid'].some(name => sent.getAll(name).some(v => v.trim()))
            || words(sent.getAll('notTolerated')).length > 0
            || sent.get('diet') !== 'Omnivore';
    };

    // Scrolling the question into view can put its answer where the button just was, so the second
    // tap of a double tap would answer unread: the answer waits longer than any double tap takes.
    const ANSWER_HOLD_MS = 800;
    let answerHold = 0;
    const holdAnswer = answer => {
        answer.disabled = true;
        clearTimeout(answerHold);
        answerHold = setTimeout(() => { answer.disabled = false; }, ANSWER_HOLD_MS);
    };

    document.addEventListener('click', e => {
        const form = e.target instanceof Element ? e.target.closest('[data-asks-restrictions]')?.form : null;
        if (!form || restricted(form) || !form.checkValidity()) return;
        e.preventDefault();
        const ask = form.querySelector('[data-no-restrictions]');
        holdAnswer(ask.querySelector('button'));
        ask.hidden = false;
        ask.scrollIntoView({ block: 'nearest' });
    });

    // toggle does not bubble: listen in the capture phase.
    document.addEventListener('toggle', e => {
        const sheet = e.target;
        if (!(sheet instanceof HTMLElement) || !sheet.id || !sheet.matches('.settings-sheet') || e.newState !== 'closed') return;
        const mark = document.querySelector(`[popovertarget="${CSS.escape(sheet.id)}"] [data-changed-mark]`);
        if (mark) mark.hidden = ![...sheet.querySelectorAll('input, select, textarea')].some(differs);
        const ask = sheet.closest('form')?.querySelector('[data-no-restrictions]');
        if (ask && restricted(ask.closest('form'))) ask.hidden = true;
    }, true);

    let opening = false;
    document.addEventListener('invalid', e => {
        const sheet = e.target instanceof Element ? e.target.closest('.settings-sheet[popover]') : null;
        if (!sheet || opening) return;
        opening = true; // only the first invalid field's sheet: opening a second would close the first
        setTimeout(() => { opening = false; });
        try { if (!sheet.matches(':popover-open')) sheet.showPopover(); } catch { /* no popover support */ }
    }, true);
})();
