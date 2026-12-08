// "Low FODMAP" shortcut in the allergy chips (Components/UI/TraitFields.razor): ticking it ticks
// the five FODMAP traits and the lactose switch where the form has one; unticking clears the
// five. It shows ticked only while all five and lactose (where there is a switch) are ticked,
// so turning lactose off unticks it without touching the groups. The hidden "lowFodmapWas"
// follows the shortcut, so the server (which applies a switched shortcut for the no-script
// case) takes the chips as they are. Delegated, so it survives enhanced re-renders.
(() => {
    const traits = ['Fructose', 'Sorbitol', 'Fructans', 'Gos', 'Mannitol'];
    const traitBoxes = form => traits
        .map(t => form.querySelector(`input[name="avoid"][value="${t}"]`))
        .filter(Boolean);

    const sync = (form, shortcut) => {
        const lactose = form.querySelector('input[name="lactose"]');
        shortcut.checked = traitBoxes(form).every(box => box.checked) && (!lactose || lactose.checked);
        const was = form.querySelector('input[name="lowFodmapWas"]');
        if (was) was.value = shortcut.checked ? 'true' : 'false';
    };

    document.addEventListener('change', e => {
        const input = e.target;
        const form = input.form;
        if (!form) return;
        const shortcut = form.querySelector('input[name="lowFodmap"]');
        if (!shortcut) return;

        if (input === shortcut) {
            traitBoxes(form).forEach(box => { box.checked = input.checked; });
            if (input.checked) {
                const lactose = form.querySelector('input[name="lactose"]');
                if (lactose) lactose.checked = true;
                const more = form.querySelector('[data-traits-more]');
                if (more) more.open = true;
            }
            sync(form, shortcut);
            return;
        }

        if ((input.name === 'avoid' && traits.includes(input.value)) || input.name === 'lactose') {
            sync(form, shortcut);
        }
    });
})();
