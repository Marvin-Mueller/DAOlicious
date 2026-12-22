// Day-mark chips that save on every tap ("Was sonst war" on the diary, docs/plans/diary-cofactors.md).
// Each tap sends only the chip that changed (toggle + on), so a mark set meanwhile on another
// device or from a stored copy of the page is never overwritten by the whole set. Taps that come
// while the form is still on its way wait in a queue and go one after the other: a busy form drops
// a second submit (js/app.js). After each landing the waiting chips show the state they will get.
//
// The complaint sheet's folded chips count only once one was changed: its marker field
// (data-sent-on-change) stays off until then, so saving a complaint for another day keeps that
// day's marks.
(() => {
    const queue = new Map(); // form id -> [{ factor, on }]; the id outlives a re-rendered form

    const field = (form, name) => {
        let input = form.querySelector(`input[type=hidden][name="${name}"]`);
        if (!input) {
            input = Object.assign(document.createElement('input'), { type: 'hidden', name });
            form.append(input);
        }
        return input;
    };

    const send = form => {
        const waiting = queue.get(form.id) ?? [];
        if (!waiting.length || form.getAttribute('aria-busy') === 'true' || !form.isConnected) return;
        const { factor, on } = waiting.shift();
        field(form, 'toggle').value = factor;
        field(form, 'on').value = on ? 'true' : 'false';
        form.requestSubmit();
    };

    document.addEventListener('change', e => {
        const input = e.target;
        if (!(input instanceof HTMLInputElement) || input.type !== 'checkbox' || input.name !== 'factor') return;
        input.form?.querySelectorAll('input[data-sent-on-change]').forEach(el => { el.disabled = false; });
        const form = input.closest('form[data-day-chips]');
        if (!form) return;
        const waiting = queue.get(form.id) ?? [];
        waiting.push({ factor: input.value, on: input.checked });
        queue.set(form.id, waiting);
        send(form);
    });

    // Blazor patches the form in place after each save: the chips still waiting get their state
    // back, and the next one goes.
    const next = () => setTimeout(() => document.querySelectorAll('form[data-day-chips]').forEach(form => {
        const waiting = queue.get(form.id);
        if (!waiting?.length) return;
        waiting.forEach(({ factor, on }) => {
            const chip = form.querySelector(`input[type=checkbox][value="${factor}"]`);
            if (chip) chip.checked = on;
        });
        send(form);
    }));
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', next));
})();
