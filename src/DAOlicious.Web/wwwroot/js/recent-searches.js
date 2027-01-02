// Recent searches (docs/features/redesign.md, prototype "Zuletzt gesucht"): while the recipe search is
// focused and empty, what it understands and the last few searches show as chips under it; a tap searches.
// Kept on this device only (localStorage), never sent anywhere; set with textContent.
// Document-level listeners: they survive Blazor's enhanced navigation.
(() => {
    'use strict';

    const key = 'dao-recent-searches';
    const max = 5;
    const read = () => {
        try { return JSON.parse(localStorage.getItem(key) ?? '[]').filter(s => typeof s === 'string'); } catch { return []; }
    };
    const save = text => {
        const word = text.trim();
        if (word.length < 2) return;
        const list = [word, ...read().filter(s => s.toLowerCase() !== word.toLowerCase())].slice(0, max);
        try { localStorage.setItem(key, JSON.stringify(list)); } catch { /* private mode: no memory */ }
    };

    const input = () => document.querySelector('form[data-live-search] input[name="q"]');
    const box = () => document.querySelector('[data-recent]');

    const render = () => {
        const field = input();
        const panel = box();
        if (!field || !panel) return;
        const list = read();
        // Shown while the field (or a chip, for keyboard users) has focus and the field is empty.
        const focused = document.activeElement === field || panel.contains(document.activeElement);
        const show = focused && field.value.trim() === '';
        panel.hidden = !show;
        if (!show) return;
        panel.querySelector('[data-recent-own]').hidden = list.length === 0;
        const chips = panel.querySelector('[data-recent-list]');
        chips.replaceChildren(...list.map(word => {
            const chip = document.createElement('button');
            chip.type = 'button';
            chip.className = 'chip';
            chip.dataset.recentWord = '';
            chip.textContent = word;
            return chip;
        }));
    };

    document.addEventListener('focusin', e => { if (e.target === input()) render(); });
    document.addEventListener('input', e => { if (e.target === input()) render(); });
    // Leaving the field remembers what was searched (a chip tap keeps the field focused first).
    document.addEventListener('focusout', e => {
        const field = input();
        if (e.target !== field && !box()?.contains(e.target)) return;
        if (e.target === field) save(field.value);
        setTimeout(render, 150);
    });
    // Live search patches the page (enhanced navigation), which puts the server markup back:
    // show the chips again if the field is still focused and empty.
    const hook = () => {
        if (window.Blazor?.addEventListener) window.Blazor.addEventListener('enhancedload', () => { refocus(); render(); });
        else setTimeout(hook, 100);
    };
    hook();
    document.addEventListener('pointerdown', e => {
        if (e.target instanceof Element && e.target.closest('[data-recent-word]')) e.preventDefault();
    });
    document.addEventListener('click', e => {
        const chip = e.target instanceof Element ? e.target.closest('[data-recent-word]') : null;
        const field = input();
        if (!chip || !field) return;
        field.value = chip.textContent;
        field.dispatchEvent(new Event('input', { bubbles: true }));
        save(field.value);
    });
    // A chip taken away is gone from the page: the focus goes to the next one, or back to the field.
    let removed = -1;
    const chips = () => [...document.querySelectorAll('.active-filters a')];
    document.addEventListener('click', e => {
        removed = e.target instanceof Element ? chips().indexOf(e.target.closest('.active-filters a')) : -1;
    });
    const refocus = () => {
        if (removed < 0) return;
        const left = chips();
        (left[Math.min(removed, left.length - 1)] ?? input())?.focus({ preventScroll: true });
        removed = -1;
    };
    document.addEventListener('keydown', e => { if (e.key === 'Enter' && e.target === input()) save(e.target.value); });
})();
