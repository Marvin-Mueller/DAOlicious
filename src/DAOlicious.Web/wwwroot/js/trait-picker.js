// Allergy picker on the person page and the guest sheet (Components/UI/TraitFields.razor,
// ADR 0029): a search field inside "All N" filters the trait chips while typing. Without JS
// the field stays hidden and every group simply shows. Document-level listeners: they
// survive Blazor's enhanced navigation.
(() => {
    'use strict';

    const fold = s => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();

    function reveal() {
        for (const box of document.querySelectorAll('[data-trait-search-box][hidden]')) box.hidden = false;
    }

    function filter(input) {
        const picker = input.closest('[data-trait-picker]');
        const query = fold(input.value);
        for (const chip of picker.querySelectorAll('[data-trait-chip]')) {
            chip.hidden = query !== '' && !fold(chip.textContent).includes(query);
        }
        // A trait's caution (e.g. nickel) follows its chip; a shared one (FODMAP) stays while any
        // of its chips does.
        for (const hint of picker.querySelectorAll('[data-trait-hint]')) {
            const chips = hint.dataset.traitHint.split(' ').map(trait =>
                hint.parentElement.querySelector(`input[name="avoid"][value="${trait}"]`)?.closest('[data-trait-chip]'));
            hint.hidden = chips.every(chip => !!chip?.hidden);
        }
        // Hide what has no visible chip left: chip rows, labelled parts, families, groups.
        for (const row of picker.querySelectorAll('.chip-choices')) {
            row.hidden = !row.querySelector('[data-trait-chip]:not([hidden])');
        }
        for (const part of picker.querySelectorAll('[data-trait-part], [data-trait-family], [data-trait-group]')) {
            part.hidden = !part.querySelector('[data-trait-chip]:not([hidden])');
        }
        // Inside "All": "Nothing found." or, when the only matches sit above, "Already above."
        const panel = picker.querySelector('.traits__all');
        const inPanel = !!panel?.querySelector('[data-trait-chip]:not([hidden])');
        const anywhere = !!picker.querySelector('[data-trait-chip]:not([hidden])');
        const none = picker.querySelector('[data-trait-none]');
        if (none) none.hidden = query === '' || anywhere;
        const above = picker.querySelector('[data-trait-above]');
        if (above) above.hidden = query === '' || inPanel || !anywhere;
    }

    // Closing "All" clears the search, so chosen and common chips above never stay hidden.
    document.addEventListener('toggle', e => {
        const all = e.target;
        if (!(all instanceof HTMLDetailsElement) || all.open || !all.matches('.traits__all')) return;
        const input = all.querySelector('[data-trait-search]');
        if (input && input.value !== '') {
            input.value = '';
            filter(input);
        }
    }, true);

    document.addEventListener('input', e => {
        if (e.target instanceof HTMLInputElement && e.target.matches('[data-trait-search]')) filter(e.target);
    });
    // Enter in the search field must not submit the person form.
    document.addEventListener('keydown', e => {
        if (e.key === 'Enter' && e.target instanceof HTMLInputElement && e.target.matches('[data-trait-search]')) {
            e.preventDefault();
        }
    });

    const start = () => {
        reveal();
        window.Blazor?.addEventListener('enhancedload', reveal);
    };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', start);
    else start();
})();
