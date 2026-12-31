// The check page of a told recipe (ToldVoice.razor, docs/features/family-voices.md): the recording
// still lies on this device only. It goes along with "Speichern" when the switch is on. The device's
// copy goes at once when the status page says that nobody wants it ([data-told-taken]), a kept one
// only when the recipe has it (js/pages/voice-recorder.js). The status page of the reading job moves
// it away from "Erzählen" ([data-told-sent]), so the next recipe can be told before this one is checked.
(() => {
    const parts = window.dao.voiceParts; // js/voice-parts.js
    const $ = (sel, root = document) => root.querySelector(sel);

    // The words of js/pages/tell.js, unless they belong to another recording that is still being corrected.
    const dropWords = id => {
        const key = 'dao-tell-words';
        try { if (JSON.parse(localStorage.getItem(key))?.id === id) localStorage.removeItem(key); } catch { /* it writes over them */ }
    };

    // While the recording is on its way into the form, "Speichern" waits for it: it would be lost.
    // Not for ever: one that does not arrive stays on the device, and the saved recipe offers it.
    const longestMs = 15000;
    let attaching = null;
    let isHeld = false;

    const attach = async el => {
        const { told, of, from } = el.dataset;
        const id = Number(told);
        // Still under the name of "Erzählen" when the status page was never shown.
        await parts.move(from, of, id);
        dropWords(id);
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

    const init = () => {
        const taken = $('[data-told-taken]');
        if (taken) parts.dropOne(taken.dataset.of, Number(taken.dataset.toldTaken));
        // Its words are with a draft now: out of the recorder's sight, which drops what it finds for the next
        // recipe. Reading failed: back, the retry starts on "Erzählen".
        const sent = $('[data-told-sent]');
        if (sent) parts.move(sent.dataset.from, sent.dataset.of, Number(sent.dataset.toldSent));
        const back = $('[data-told-back]');
        if (back) parts.move(back.dataset.of, back.dataset.from, Number(back.dataset.toldBack));
        const el = $('[data-told]');
        if (!el || el.dataset.ready !== undefined) return;
        el.dataset.ready = '';
        const mine = attaching = Promise.race([attach(el), new Promise(resolve => { setTimeout(resolve, longestMs); })])
            .catch(error => console.warn('The recording could not be attached:', error))
            .then(() => { if (attaching === mine) attaching = null; });
    };

    document.addEventListener('change', e => {
        if (e.target instanceof Element && e.target.matches('[data-told-keep]')) {
            $('[data-told-audio]', e.target.closest('[data-told]')).disabled = !e.target.checked;
        }
    });
    // On window, before js/app.js sends it: a discarded draft takes no recording along, and leaves it on
    // the device. Set anew each time, because the submit before may not have gone through.
    window.addEventListener('submit', e => {
        const el = $('[data-told]', e.target);
        if (!el) return;
        const { target: form, submitter } = e;
        const isSave = submitter?.value !== 'discard' && submitter?.value !== 'units';
        if (isSave && attaching) {
            e.preventDefault();
            e.stopImmediatePropagation();
            if (isHeld) return;
            isHeld = true;
            submitter?.setAttribute('aria-busy', 'true');
            attaching.then(() => {
                isHeld = false;
                submitter?.removeAttribute('aria-busy');
                if (form.isConnected) form.requestSubmit(submitter);
            });
            return;
        }
        $('[data-told-audio]', el).disabled = !isSave || !$('[data-told-keep]', el).checked;
    }, true);

    window.Blazor?.addEventListener('enhancedload', init);
    init();
})();
