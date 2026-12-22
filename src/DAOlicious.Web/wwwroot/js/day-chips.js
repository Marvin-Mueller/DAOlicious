// Day-mark chips in forms that save more than the marks (docs/plans/diary-cofactors.md): the
// complaint sheet and an earlier day's test check. Only the chips that differ from their preset go,
// each as toggle + on (data-sent-on-change turns the post of the marks on), so a mark set meanwhile
// on the page, on another device or from a stored copy of the page is never overwritten.
// "Was sonst war" on the page are instant forms of their own (js/instant.js).
(() => {
    const chips = root => [...root.querySelectorAll('input[type=checkbox][name=factor]')];

    document.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        const marker = form.querySelector('input[data-sent-on-change]');
        if (!marker) return;
        form.querySelectorAll('input[data-day-delta]').forEach(el => el.remove());
        const changed = chips(form).filter(chip => chip.checked !== chip.defaultChecked);
        marker.disabled = changed.length === 0;
        changed.forEach(chip => {
            for (const [name, value] of [['toggle', chip.value], ['on', chip.checked ? 'true' : 'false']]) {
                const field = Object.assign(document.createElement('input'), { type: 'hidden', name, value });
                field.setAttribute('data-day-delta', '');
                form.append(field);
            }
        });
    }, true);

    // The complaint sheet starts from today's chips as the page shows them now (a tap there may
    // not be in the server's copy yet, or may have been put back), and a closed sheet drops what
    // was tapped in it.
    document.addEventListener('beforetoggle', e => {
        const sheet = e.target;
        if (!(sheet instanceof HTMLElement) || sheet.id !== 'diary-complaint') return;
        for (const chip of chips(sheet)) {
            const shown = document.querySelector(`.diary__else button[data-factor="${CSS.escape(chip.value)}"]`);
            if (e.newState === 'open' && shown) chip.defaultChecked = shown.getAttribute('aria-pressed') === 'true';
            chip.checked = chip.defaultChecked;
        }
    }, true);
})();
