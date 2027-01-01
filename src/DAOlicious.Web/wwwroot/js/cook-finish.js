// The cooking mode's last screen (docs/features/after-cooking.md). The form works without this; here:
//  - without a connection the tap waits in the device's outbox (js/outbox.js) and the recipe opens;
//  - "not tolerated" goes on at the question which ingredient it was: an enhanced post would drop
//    the "#vertragen" of the redirect, so that one is a plain post;
//  - leaving by another way forward (photo, own version, next version) takes the pantry's amounts out and stores what is left too.
(() => {
    const finishForm = () => document.querySelector('form[data-cook-finish]');
    const wait = (form, submitter) => {
        const fields = [...new FormData(form, submitter)]
            .filter(([name]) => name !== '__RequestVerificationToken')
            .map(([name, value]) => [name, String(value)]);
        // No key: a later "Fertig" without an answer must not replace a waiting one with an answer,
        // and the server takes the pantry's amounts out only once.
        return window.dao.outbox.add({ path: new URL(form.action).pathname, fields });
    };
    const settle = target => {
        const form = finishForm();
        const left = form?.querySelector('[name="left"]:checked')?.value ?? '0';
        if ((form?.dataset.cookFinish === 'pantry' || left !== '0') && target.closest?.('[data-cook-left]')) wait(form);
    };

    window.addEventListener('submit', e => {
        const form = e.target;
        if (!form.matches?.('form[data-cook-finish]')) {
            settle(form);
            return;
        }
        if (!navigator.onLine && wait(form, e.submitter)) {
            e.preventDefault();
            e.stopImmediatePropagation();
            window.Blazor.navigateTo(document.querySelector('.cook [data-swipe-close]').href);
            return;
        }
        if (form.querySelector('[name="notTolerated"]:checked')) form.removeAttribute('data-enhance');
    }, true);

    // Folding "Nicht ganz" away takes its ticks back: nobody sees them any more.
    window.addEventListener('toggle', e => {
        if (!e.target.matches?.('.cook-finish__except') || e.target.open) return;
        e.target.querySelectorAll('input:checked').forEach(tick => { tick.checked = false; });
    }, true);

    window.addEventListener('click', e => {
        const link = e.target.closest?.('a[href]');
        if (link) settle(link);
    }, true);
})();
