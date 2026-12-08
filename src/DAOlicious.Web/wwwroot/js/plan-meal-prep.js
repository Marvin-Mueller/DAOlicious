// Freezer stepper in the meal-prep sheet (Components/UI/PlanMealPrep.razor): the minus and plus
// buttons change the number field within its min and max. Without script the field is typed
// in directly. Delegated, so it survives enhanced re-renders.
(() => {
    document.addEventListener('click', e => {
        const button = e.target.closest('[data-meal-prep-stepper] [data-step]');
        if (!button) return;
        const input = button.closest('[data-meal-prep-stepper]').querySelector('input[type=number]');
        if (!input) return;
        const min = Number(input.min || 0);
        const max = Number(input.max || 99);
        const next = Math.min(max, Math.max(min, (Number(input.value) || 0) + Number(button.dataset.step)));
        input.value = String(next);
        input.dispatchEvent(new Event('input', { bubbles: true }));
    });
})();
