// Chip lists on the person page ("Mag nicht", "Verträgt trotzdem", "Verträgt nicht";
// Components/UI/ChipInput.razor).
// Enter, "+" or picking a suggestion turns the typed word into a chip; tapping a chip
// removes it. The chips are ticked checkboxes named like the field, so the normal form post
// saves them. Document-level listeners: they survive Blazor's enhanced navigation.
(() => {
    'use strict';

    const norm = s => s.trim().replace(/\s+/g, ' ');
    const box = el => el instanceof Element ? el.closest('[data-chip-input]') : null;

    function add(root) {
        const input = root.querySelector('[data-chip-input-field]');
        const chips = root.querySelector('[data-chip-input-chips]');
        const max = Number(root.dataset.max) || 20;
        // A pasted "Oliven, Koriander" still becomes two chips.
        const words = input.value.split(/[,;\n]/).map(norm).filter(w => w.length >= 2);
        for (const word of words) {
            const existing = [...chips.querySelectorAll('input')].map(i => i.value.toLowerCase());
            if (existing.includes(word.toLowerCase()) || existing.length >= max) continue;
            const added = chip(chips, word);
            chips.append(added);
            land(added);
        }
        input.value = '';
        input.focus();
    }

    const { token, ms } = window.dao;
    const still = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

    // The new word lands among the others.
    function land(label) {
        label.animate(still() ? { opacity: [0, 1] } : { opacity: [0, 1], scale: [0.6, 1] },
            { duration: ms(still() ? '--dur-fade' : '--dur-slow'), easing: token('--ease-spring') });
    }

    // Removes a chip; the ones behind it glide into the gap.
    function remove(label) {
        const rest = [...label.parentElement.children].filter(other => other !== label);
        const before = rest.map(other => other.getBoundingClientRect());
        label.remove();
        if (still()) return;
        rest.forEach((other, i) => {
            const now = other.getBoundingClientRect();
            const [x, y] = [before[i].left - now.left, before[i].top - now.top];
            if (x || y) other.animate({ translate: [`${x}px ${y}px`, '0 0'] }, { duration: ms('--dur'), easing: token('--ease-soft') });
        });
    }

    // Same markup as the server renders: label.chip > checkbox + text + x icon.
    function chip(chips, word) {
        const template = chips.closest('[data-chip-input]').querySelector('template[data-chip-input-template]');
        const label = template.content.firstElementChild.cloneNode(true);
        label.querySelector('input').value = word;
        label.querySelector('span').textContent = word;
        return label;
    }

    document.addEventListener('keydown', e => {
        if (e.key !== 'Enter' || !e.target.matches?.('[data-chip-input-field]')) return;
        e.preventDefault();
        add(box(e.target));
    });

    document.addEventListener('click', e => {
        const button = e.target instanceof Element ? e.target.closest('[data-chip-input-add]') : null;
        if (!button) return;
        e.preventDefault();
        add(box(button));
    });

    // Picking a suggestion from the list adds it right away (no Enter needed).
    document.addEventListener('input', e => {
        const input = e.target;
        if (!input.matches?.('[data-chip-input-field]') || !input.list) return;
        const picked = e.inputType === 'insertReplacementText';
        if (picked && [...input.list.options].some(o => o.value === input.value)) add(box(input));
    });

    // Tapping a chip unticks it; with JS it disappears instead of staying greyed out.
    document.addEventListener('change', e => {
        const input = e.target;
        if (!input.matches?.('.chip-input__chip input') || input.checked) return;
        const root = box(input);
        remove(input.closest('.chip-input__chip'));
        root?.querySelector('[data-chip-input-field]')?.focus();
    });
})();
