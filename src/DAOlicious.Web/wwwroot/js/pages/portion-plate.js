// The person's portion on the plate follows the age and appetite chosen (PersonAgeGroup.razor),
// before saving. The factors come with the options, so nothing is counted twice.
(() => {
    document.addEventListener('change', e => {
        const group = e.target instanceof Element ? e.target.closest('fieldset[data-tour="person-age-group"]') : null;
        const plate = group?.querySelector('[data-portion-plate]');
        if (!plate) return;
        const share = [group.querySelector('[name="ageGroup"]').selectedOptions[0], group.querySelector('[name="appetite"]:checked')]
            .reduce((all, choice) => all * Number(choice?.dataset.factor ?? 1), 1);
        plate.style.setProperty('--share', share);
        const quarters = String(Math.min(5, Math.max(1, Math.round(share * 4))));
        for (const line of group.querySelectorAll('[data-portion-says]')) {
            line.hidden = line.dataset.portionSays !== quarters;
            if (!line.hidden) plate.querySelector('[data-portion-share]').textContent = line.dataset.fraction;
        }
    });
})();
