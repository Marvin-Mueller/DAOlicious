// Allergy picker on the person page and the guest sheet (Components/UI/TraitFields.razor,
// ADR 0029): a search field inside "All N" filters the trait chips while typing; a word for an
// allergy that is no choice itself ("Milben") leads to the choices it cross-reacts with. Without JS
// the field stays hidden and every group simply shows. Document-level listeners: they
// survive Blazor's enhanced navigation.
(() => {
    'use strict';

    const fold = s => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();

    function reveal() {
        for (const box of document.querySelectorAll('[data-trait-search-box][hidden]')) box.hidden = false;
    }

    // "Katzenallergie", "alergia al gato" and "allergic to cats" all become the food or animal and
    // one word "allergy", so the words listed for a lead need no form for each way to say it.
    const plain = s => fold(s).replace(/all?erg\p{L}*/gu, ' allergy ').match(/\p{L}+/gu) ?? [];

    // A lead shows from the fourth letter of a listed word on ("mil" may still become "Milch"), or
    // when all its words stand in the search as whole words: "cat allergy", but not "catfish". The
    // word "allergy" alone meets nothing. Longer words may also go on ("Zeckenbisse").
    function leadsTo(lead, query) {
        const said = plain(query);
        const typed = said.join(' ');
        return lead.dataset.traitWords.split(',').map(plain).some(words =>
            (typed.length >= 4 && words.join(' ').startsWith(typed)) ||
            words.every(word => said.includes(word)) ||
            (words.length === 1 && words[0].length >= 5 && said.some(word => word.startsWith(words[0]))));
    }

    // Shows the lines of the leads a search meets and returns the traits they lead to.
    function showLeads(picker, query) {
        const traits = new Set();
        for (const lead of picker.querySelectorAll('[data-trait-lead]')) {
            lead.hidden = !leadsTo(lead, query);
            if (!lead.hidden) lead.dataset.traitLead.split(' ').forEach(trait => traits.add(trait));
        }
        return traits;
    }

    function filter(input) {
        const picker = input.closest('[data-trait-picker]');
        const query = fold(input.value);
        const led = showLeads(picker, query);
        for (const chip of picker.querySelectorAll('[data-trait-chip]')) {
            chip.hidden = query !== '' && !fold(chip.textContent).includes(query) &&
                !led.has(chip.querySelector('input').value);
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
