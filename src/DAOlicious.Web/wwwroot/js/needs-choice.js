// A form that would store nothing yet ([data-needs-choice]) keeps its submit button off until a chip
// is ticked or a text field filled: otherwise the sheet closes and takes the sentence with it.
// Without JavaScript the server answers an empty post with a notice.
(() => {
    const isChosen = field => field.type === 'checkbox' ? field.checked : field.name === 'what' && field.value.trim() !== '';

    const sync = form => {
        const button = form?.matches('[data-needs-choice]') && form.querySelector('.sheet__actions button[type=submit]');
        if (button) button.disabled = ![...form.elements].some(isChosen);
    };

    const arm = () => document.querySelectorAll('form[data-needs-choice]').forEach(sync);

    document.addEventListener('input', e => { if (e.target instanceof HTMLInputElement) sync(e.target.form); });
    window.Blazor?.addEventListener('enhancedload', arm);
    arm();
})();
