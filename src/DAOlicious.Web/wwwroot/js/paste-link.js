// "Einfügen" beside a link field ([data-paste-link] names the field): puts the link from the
// clipboard into it, also out of a shared text such as "Look at this: https://…". The button
// shows only where a page may read the clipboard; a refusal leaves the field focused to paste
// by hand.
(() => {
    const arm = () => document.querySelectorAll('[data-paste-link]').forEach(button => {
        button.hidden = typeof navigator.clipboard?.readText !== 'function';
    });

    document.addEventListener('click', async e => {
        const button = e.target instanceof Element ? e.target.closest('[data-paste-link]') : null;
        const field = button && document.getElementById(button.dataset.pasteLink);
        if (!field) return;
        let text = '';
        try { text = (await navigator.clipboard.readText()).trim(); } catch { /* not allowed */ }
        if (!text) { field.focus(); return; }
        field.value = text.match(/https?:\/\/[^\s<>"'“”„«»‹›]+/i)?.[0].replace(/[.,;:!?…)\]]+$/, '') ?? text;
        field.dispatchEvent(new Event('input', { bubbles: true }));
        field.reportValidity(); // the browser says so when that was no link
    });

    window.Blazor?.addEventListener('enhancedload', arm);
    arm();
})();
