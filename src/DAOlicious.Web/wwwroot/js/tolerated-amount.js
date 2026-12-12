// "Tolerated up to" stepper on the person page (Components/UI/ToleratedAmountFields.razor):
// minus and plus change the grams in steps of 5, of 1 below 10 g (as the diary's offers round),
// within the field's min and max. An empty field means "in any amount"; plus starts it at 5.
// Without script the number is typed. Delegated, so it survives enhanced re-renders.
(() => {
    document.addEventListener('click', e => {
        const button = e.target instanceof Element ? e.target.closest('[data-upto-stepper] [data-upto-step]') : null;
        if (!button) return;
        const input = button.closest('[data-upto-stepper]').querySelector('input[type=number]');
        if (!input) return;
        const min = Number(input.min || 1);
        const max = Number(input.max || 5000);
        const up = Number(button.dataset.uptoStep) > 0;
        const now = Number(input.value) || 0;
        let next;
        if (now === 0) next = up ? 5 : min;
        else if (up) next = now < 10 ? now + 1 : Math.floor(now / 5) * 5 + 5;
        else next = now <= 10 ? now - 1 : Math.ceil(now / 5) * 5 - 5;
        input.value = String(Math.min(max, Math.max(min, next)));
        input.dispatchEvent(new Event('input', { bubbles: true }));
    });
    // A typed amount is kept within min and max too, so "Speichern" never meets an invalid field
    // in a closed sheet (js/settings-sheets.js opens it as a fallback).
    document.addEventListener('change', e => {
        const input = e.target instanceof HTMLInputElement && e.target.closest('[data-upto-stepper]') ? e.target : null;
        if (!input || input.type !== 'number' || input.value === '') return;
        const value = Math.round(Number(input.value));
        if (!Number.isFinite(value)) return;
        input.value = String(Math.min(Number(input.max || 5000), Math.max(Number(input.min || 1), value)));
    });
})();
