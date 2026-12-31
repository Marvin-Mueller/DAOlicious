// The check page of a told recipe (ToldVoice.razor, docs/features/family-voices.md): the recording
// still lies on this device only. It goes along with "Speichern" when the switch is on. The device's
// copy goes when the status page says so ([data-told-taken]): the app has the recording by then, or
// the person did not want it kept.
(() => {
    const parts = window.dao.voiceParts; // js/pages/voice-parts.js
    const $ = (sel, root = document) => root.querySelector(sel);
    const week = 7 * 24 * 60 * 60 * 1000;

    // The words of js/pages/tell.js, unless they belong to another recording that is still being corrected.
    const dropWords = id => {
        const key = 'dao-tell-words';
        try { if (JSON.parse(localStorage.getItem(key))?.id === id) localStorage.removeItem(key); } catch { /* it writes over them */ }
    };

    const init = async () => {
        const taken = $('[data-told-taken]');
        if (taken) parts.dropOne(taken.dataset.of, Number(taken.dataset.toldTaken));
        const el = $('[data-told]');
        if (!el || el.dataset.ready !== undefined) return;
        el.dataset.ready = '';
        const { told, of, from } = el.dataset;
        const id = Number(told);
        // Out of the recorder's sight: the next person can tell theirs while this recipe is still being checked.
        await parts.move(from, of, id);
        dropWords(id);
        parts.dropOlder(of, Date.now() - week, id);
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
    // Set anew each time, because the submit before may not have gone through.
    document.addEventListener('submit', e => {
        const el = $('[data-told]', e.target);
        if (!el) return;
        const isSave = e.submitter?.value !== 'discard' && e.submitter?.value !== 'units';
        $('[data-told-audio]', el).disabled = !isSave || !$('[data-told-keep]', el).checked;
    }, true);

    window.Blazor?.addEventListener('enhancedload', init);
    init();
})();
