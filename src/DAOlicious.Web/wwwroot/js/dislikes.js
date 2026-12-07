// "Mag nicht" chips on the person page (Components/UI/DislikesInput.razor).
// Enter, "+" or picking a suggestion turns the typed word into a chip; tapping a chip
// removes it. The chips are ticked checkboxes named "dislikes", so the normal form post
// saves them. Document-level listeners: they survive Blazor's enhanced navigation.
(() => {
    'use strict';

    const norm = s => s.trim().replace(/\s+/g, ' ');
    const box = el => el instanceof Element ? el.closest('[data-dislikes]') : null;

    function add(root) {
        const input = root.querySelector('[data-dislikes-input]');
        const chips = root.querySelector('[data-dislikes-chips]');
        const max = Number(root.dataset.max) || 20;
        // A pasted "Oliven, Koriander" still becomes two chips.
        const words = input.value.split(/[,;\n]/).map(norm).filter(w => w.length >= 2);
        for (const word of words) {
            const existing = [...chips.querySelectorAll('input')].map(i => i.value.toLowerCase());
            if (existing.includes(word.toLowerCase()) || existing.length >= max) continue;
            chips.append(chip(chips, word));
        }
        input.value = '';
        input.focus();
    }

    // Same markup as the server renders: label.chip > checkbox + text + x icon.
    function chip(chips, word) {
        const template = chips.closest('[data-dislikes]').querySelector('template[data-dislikes-template]');
        const label = template.content.firstElementChild.cloneNode(true);
        label.querySelector('input').value = word;
        label.querySelector('span').textContent = word;
        return label;
    }

    document.addEventListener('keydown', e => {
        if (e.key !== 'Enter' || !e.target.matches?.('[data-dislikes-input]')) return;
        e.preventDefault();
        add(box(e.target));
    });

    document.addEventListener('click', e => {
        const button = e.target instanceof Element ? e.target.closest('[data-dislikes-add]') : null;
        if (!button) return;
        e.preventDefault();
        add(box(button));
    });

    // Picking a suggestion from the list adds it right away (no Enter needed).
    document.addEventListener('input', e => {
        const input = e.target;
        if (!input.matches?.('[data-dislikes-input]') || !input.list) return;
        const picked = e.inputType === 'insertReplacementText' || e.inputType === undefined;
        if (picked && [...input.list.options].some(o => o.value === input.value)) add(box(input));
    });

    // Tapping a chip unticks it; with JS it disappears instead of staying greyed out.
    document.addEventListener('change', e => {
        const input = e.target;
        if (!input.matches?.('.dislikes__chip input') || input.checked) return;
        const root = box(input);
        input.closest('.dislikes__chip').remove();
        root?.querySelector('[data-dislikes-input]')?.focus();
    });
})();
