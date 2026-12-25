// The check page of a told recipe (ToldVoice.razor, docs/features/family-voices.md): the recording
// still lies on this device only. It goes along with "Speichern" when the switch is on; either way
// the device's copy goes once the recipe is on its way.
(() => {
    const parts = window.dao.voiceParts; // js/pages/voice-parts.js
    const $ = (sel, root = document) => root.querySelector(sel);
    let sent = null; // { of, id } of the form under way
    const week = 7 * 24 * 60 * 60 * 1000;

    const init = async () => {
        const el = $('[data-told]');
        if (sent && location.pathname.startsWith('/import/status/')) parts.dropOne(sent.of, sent.id);
        sent = null;
        if (!el || el.dataset.ready !== undefined) return;
        el.dataset.ready = '';
        const { told, of, from } = el.dataset;
        const id = Number(told);
        // Out of the recorder's sight: the next person can tell theirs while this recipe is still being checked.
        await parts.move(from, of, id);
        try { localStorage.removeItem('dao-tell-words'); } catch { /* js/pages/tell.js writes over them */ }
        parts.dropOlder(of, Date.now() - week);
        const found = await parts.one(of, id);
        if (!found || !el.isConnected) return;
        const file = new DataTransfer();
        const type = found.blob.type;
        file.items.add(new File([found.blob], type.includes('mp4') ? 'aufnahme.m4a' : 'aufnahme.webm', { type }));
        const input = $('[data-told-audio]', el);
        input.files = file.files;
        input.disabled = !$('[data-told-keep]', el).checked;
        $('[data-told-voice]', el).hidden = false;
    };

    document.addEventListener('change', e => {
        if (e.target instanceof Element && e.target.matches('[data-told-keep]')) {
            $('[data-told-audio]', e.target.closest('[data-told]')).disabled = !e.target.checked;
        }
    });
    // Before js/app.js sends it: a discarded draft takes no recording along, and leaves it on the device.
    document.addEventListener('submit', e => {
        const el = $('[data-told]', e.target);
        if (!el) return;
        const isSave = e.submitter?.value !== 'discard' && e.submitter?.value !== 'units';
        if (!isSave) $('[data-told-audio]', el).disabled = true;
        sent = isSave ? { of: el.dataset.of, id: Number(el.dataset.told) } : null;
    }, true);

    window.Blazor?.addEventListener('enhancedload', init);
    init();
})();
