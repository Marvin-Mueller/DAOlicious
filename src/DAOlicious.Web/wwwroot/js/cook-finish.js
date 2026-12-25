// The cooking mode's last screen (docs/features/after-cooking.md). The form works without this; here:
//  - without a connection the tap waits in the device's outbox (js/outbox.js) and the recipe opens;
//  - "not tolerated" goes on at the question which ingredient it was: an enhanced post would drop
//    the "#vertragen" of the redirect, so that one is a plain post;
//  - leaving by another way forward (photo, own version, next version) takes the pantry's amounts out too.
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
        if (form?.dataset.cookFinish === 'pantry' && target.closest?.('[data-cook-left]')) wait(form);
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
        if (e.submitter?.value !== 'good' && form.querySelector('[name="notTolerated"]:checked')) form.removeAttribute('data-enhance');
    }, true);

    window.addEventListener('click', e => {
        const link = e.target.closest?.('a[href]');
        if (link) settle(link);
    }, true);
})();
