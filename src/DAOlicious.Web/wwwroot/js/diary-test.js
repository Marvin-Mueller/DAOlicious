// "Nächsten Test starten" sheet in the diary (Components/UI/DiaryTestSheet.razor): the chosen
// food's suggested amounts go into the three day fields (day 1, twice, three times). Without
// script the fields stay empty and the server takes the same suggestion. A suggestion chip of a
// histamine test fills the food field. Delegated, so it survives enhanced re-renders.
(() => {
    const fill = sheet => {
        const picked = sheet.querySelector('input[name=pick]:checked');
        const first = Number(picked?.dataset.testGrams) || 0;
        if (!first) return;
        for (let day = 1; day <= 3; day++) {
            const input = sheet.querySelector(`input[name=grams${day}]`);
            if (input) input.value = String(first * day);
        }
    };
    document.addEventListener('change', e => {
        const sheet = e.target instanceof Element && e.target.matches('input[name=pick]') ? e.target.closest('[data-test-sheet]') : null;
        if (sheet) fill(sheet);
    });
    document.addEventListener('toggle', e => {
        const sheet = e.target instanceof Element && e.target.matches('[data-test-sheet]') ? e.target : null;
        if (sheet && e.newState === 'open' && !sheet.querySelector('input[name=grams1]')?.value) fill(sheet);
    }, true);
    document.addEventListener('click', e => {
        const chip = e.target instanceof Element ? e.target.closest('[data-test-suggest]') : null;
        const input = chip?.closest('[data-test-sheet]')?.querySelector('[data-test-food]');
        if (!input) return;
        input.value = chip.dataset.testSuggest;
        input.focus();
    });
})();
