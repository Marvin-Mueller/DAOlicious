// Day-mark chips that save on every tap ("Was sonst war" on the diary, docs/plans/diary-cofactors.md).
// A tap shows at once and saves in the background (instant post, ADR 0089): the page does not
// re-render, so nothing below the chips moves. Each tap sends only the chip that changed
// (toggle + on), so a mark set meanwhile on another device or from a stored copy of the page is
// never overwritten by the whole set. The person and the day are taken at the tap: a tap still on
// its way when the page switches to another person is saved for the person it was made for.
// Taps go one after the other, so two quick taps on one chip land in their order. A save that
// does not go out or is refused puts the chip back and says "Nicht gespeichert".
//
// The complaint sheet's chips send only the chips changed in it (data-sent-on-change marks them
// on submit), so saving a complaint for another day keeps that day's other marks.
(() => {
    if (!window.fetch) return;
    let chain = Promise.resolve();

    const text = key => document.getElementById('dao-texts')?.dataset[key] ?? '';
    const valueOf = (form, name) => form.querySelector(`input[type=hidden][name="${name}"]`)?.value ?? '';

    const post = (form, factor, on) => {
        const body = new FormData();
        body.set('__RequestVerificationToken', valueOf(form, '__RequestVerificationToken'));
        body.set('personId', valueOf(form, 'personId'));
        body.set('day', valueOf(form, 'day'));
        body.set('toggle', factor);
        body.set('on', on ? 'true' : 'false');
        const saved = { person: body.get('personId'), day: body.get('day') };
        chain = chain.then(() => fetch(form.getAttribute('action'), {
            method: 'POST',
            body,
            credentials: 'same-origin',
            headers: { 'X-DAO-Instant': '1' },
            keepalive: true,
        }).then(r => { if (!r.ok || r.redirected) throw new Error(String(r.status)); })
            .catch(() => {
                // Put the chip back only where the page still shows that person and day.
                const shown = document.querySelector(`form[data-day-chips]#${CSS.escape(form.id)}`);
                if (shown && valueOf(shown, 'personId') === saved.person && valueOf(shown, 'day') === saved.day) {
                    const chip = shown.querySelector(`input[type=checkbox][name=factor][value="${CSS.escape(factor)}"]`);
                    if (chip) chip.checked = !on;
                }
                window.dao?.showError?.(text('textNotSaved'), '', null, false);
            }));
    };

    document.addEventListener('change', e => {
        const input = e.target;
        if (!(input instanceof HTMLInputElement) || input.type !== 'checkbox' || input.name !== 'factor') return;
        const form = input.form;
        if (!form) return;
        if (form.matches('[data-day-chips]')) {
            post(form, input.value, input.checked);
            // The complaint sheet starts from today's marks: it shows the tap too.
            document.querySelectorAll(`#diary-complaint input[type=checkbox][name=factor][value="${CSS.escape(input.value)}"]`)
                .forEach(chip => { chip.checked = input.checked; });
            return;
        }
        if (form.querySelector('input[data-sent-on-change]')) input.toggleAttribute('data-changed', true);
    });

    // The complaint sheet: only the changed chips go, each as toggle + on; untouched ones are not sent.
    document.addEventListener('submit', e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement)) return;
        form.querySelectorAll('input[data-day-delta]').forEach(el => el.remove());
        const changed = [...form.querySelectorAll('input[type=checkbox][name=factor][data-changed]')];
        const marker = form.querySelector('input[data-sent-on-change]');
        if (!marker) return;
        marker.disabled = changed.length === 0;
        changed.forEach(chip => {
            for (const [name, value] of [['toggle', chip.value], ['on', chip.checked ? 'true' : 'false']]) {
                form.append(Object.assign(document.createElement('input'), { type: 'hidden', name, value }));
                form.lastElementChild.setAttribute('data-day-delta', '');
            }
        });
    }, true);
})();
