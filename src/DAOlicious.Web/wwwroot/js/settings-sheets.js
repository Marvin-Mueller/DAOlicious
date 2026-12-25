// Settings sheets inside one form (PersonSettings.razor): a sheet's fields stay
// in the form while it is closed, so one "Speichern" keeps every change.
// - A row whose sheet holds unsaved changes says so once the sheet closes (SettingsRow Changed),
//   so a tick never looks like it did nothing.
// - A field the browser finds invalid on submit sits in a closed popover it cannot focus, and the
//   submit would fail without a word: the first such field's sheet opens, so the browser can show
//   its message there.
// - "Person hinzufügen" with nothing chosen opens the question below it instead of saving; the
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

    // The same rule as IntoleranceSettings.HasRestrictions, on what the form would send.
    const restricted = form => {
        const sent = new FormData(form);
        return ['histamine', 'lactose', 'lowFodmap', 'avoid', 'notTolerated'].some(name => sent.getAll(name).some(v => v.trim()))
            || sent.get('diet') !== 'Omnivore';
    };

    document.addEventListener('click', e => {
        const form = e.target instanceof Element ? e.target.closest('[data-asks-restrictions]')?.form : null;
        if (!form || restricted(form) || !form.checkValidity()) return;
        e.preventDefault();
        const ask = form.querySelector('[data-no-restrictions]');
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
