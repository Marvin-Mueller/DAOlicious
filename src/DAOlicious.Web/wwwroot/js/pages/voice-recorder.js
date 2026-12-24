// Recording someone who tells a recipe (docs/features/family-voices.md): Components/UI/VoiceRecorder.razor
// inside a form. The browser's own MediaRecorder makes the file and puts it into the form's file
// field "audio", so the form is sent like any other. Loaded with the page (js/page-scripts.js).
//  - Every few seconds the part recorded so far goes into IndexedDB, on this device only. It is
//    dropped once the server has stored the recording; until then a closed app, a call or a lost
//    connection costs nothing: the sheet offers it again.
//  - Closing the sheet pauses, leaving the page ends the recording and frees the microphone.
(() => {
    const $ = (sel, root) => root.querySelector(sel);
    const partMs = 2000;
    // MP4 first: every browser plays it; WebM is for those that cannot record MP4.
    const types = ['audio/mp4', 'audio/webm;codecs=opus', 'audio/webm'];

    // Parts on the device -----------------------------------------------------------
    let opened = null;
    const database = () => opened ??= new Promise((resolve, reject) => {
        const request = indexedDB.open('dao-voice', 1);
        request.onupgradeneeded = () => request.result.createObjectStore('parts', { keyPath: ['recipe', 'n'] });
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => { opened = null; reject(request.error); };
    });
    const inParts = async (mode, work) => {
        const store = (await database()).transaction('parts', mode).objectStore('parts');
        const request = work(store);
        return new Promise((resolve, reject) => {
            store.transaction.oncomplete = () => resolve(request.result);
            store.transaction.onerror = () => reject(store.transaction.error);
            store.transaction.onabort = () => reject(store.transaction.error);
        });
    };
    const allOf = recipe => IDBKeyRange.bound([recipe], [recipe, []]);
    // Without storage (private mode, full device) the recording still works, only unprotected.
    const quietly = promise => promise.catch(() => null);
    const drop = recipe => quietly(inParts('readwrite', store => store.delete(allOf(recipe))));

    // The recording under way: one at a time, on the page it was started on.
    let take = null;
    const clock = seconds => `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, '0')}`;

    const elapsed = () => take.before + (take.since ? (performance.now() - take.since) / 1000 : 0);

    const show = (box, state) => {
        box.dataset.state = state;
        const button = $('[data-recorder-toggle]', box);
        button.setAttribute('aria-label', { recording: box.dataset.textPause, paused: box.dataset.textResume }[state] ?? box.dataset.textRecord);
        $('[data-recorder-live]', box).hidden = state === 'done' || !canRecord();
        $('[data-recorder-result]', box).hidden = state !== 'done';
    };
    const say = (box, text) => { $('[data-recorder-status]', box).textContent = text ?? ''; };

    const canRecord = () => typeof MediaRecorder === 'function' && !!navigator.mediaDevices?.getUserMedia;

    // Shows a finished recording and puts it into the form.
    const finish = (box, blob, seconds) => {
        const extension = blob.type.includes('mp4') ? 'm4a' : 'webm';
        const files = new DataTransfer();
        files.items.add(blob instanceof File ? blob : new File([blob], `aufnahme.${extension}`, { type: blob.type }));
        $('[data-recorder-file]', box).files = files.files;
        const preview = $('[data-recorder-preview]', box);
        URL.revokeObjectURL(preview.src);
        // A copy that is audio or nothing: a chosen file's own type (say text/html) never becomes an address of this site.
        blob.arrayBuffer().then(bytes => {
            preview.src = URL.createObjectURL(new Blob([bytes], { type: blob.type.startsWith('audio/') ? blob.type : '' }));
        });
        const field = $('[data-voice-seconds]', box.closest('form'));
        const put = value => { if (field && Number.isFinite(value)) field.value = String(Math.round(value)); };
        put(seconds ?? 0);
        // The file's own length counts: a chosen one has no other, and a recovered one ends with its last stored part.
        preview.addEventListener('loadedmetadata', () => put(preview.duration), { once: true });
        show(box, 'done');
    };

    const awake = async () => {
        try { return await navigator.wakeLock?.request('screen'); } catch { return null; }
    };

    const start = async (box, recipe) => {
        say(box, '');
        let stream;
        try {
            stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1, autoGainControl: true, noiseSuppression: true } });
        } catch {
            say(box, box.dataset.textDenied);
            return;
        }
        // Gone or started twice while the browser asked for permission.
        if (take || !box.isConnected) { stream.getTracks().forEach(t => t.stop()); return; }
        await drop(recipe);
        const mimeType = types.find(t => MediaRecorder.isTypeSupported(t));
        const recorder = new MediaRecorder(stream, { mimeType, audioBitsPerSecond: 64000 });
        const parts = [];
        const now = take = { box, recipe, stream, recorder, before: 0, since: performance.now(), wake: null, timer: 0 };
        recorder.ondataavailable = e => {
            if (!e.data.size) return;
            parts.push(e.data);
            quietly(inParts('readwrite', store => store.put({ recipe, n: parts.length, data: e.data, type: recorder.mimeType, seconds: now.length ?? elapsed() })));
        };
        recorder.onstop = () => {
            stream.getTracks().forEach(t => t.stop());
            if (box.isConnected && parts.length) finish(box, new Blob(parts, { type: recorder.mimeType }), now.length);
            else if (box.isConnected) show(box, 'idle');
        };
        // A call or another app took the microphone: keep what there is.
        stream.getAudioTracks()[0].onended = () => stop(now);
        recorder.start(partMs);
        show(box, 'recording');
        now.timer = setInterval(() => {
            $('[data-recorder-time]', box).textContent = clock(elapsed());
            if (elapsed() >= Number(box.dataset.maxSeconds)) stop(now);
        }, 250);
        now.wake = await awake();
        if (take !== now) now.wake?.release();
    };

    const stop = which => {
        if (!which || take !== which) return;
        which.length = elapsed();
        clearInterval(which.timer);
        which.wake?.release();
        take = null;
        which.recorder.stop();
    };

    const pause = () => {
        if (take?.recorder.state !== 'recording') return;
        take.before = elapsed();
        take.since = 0;
        // What was said last goes to the device now, not with the next part.
        take.recorder.requestData();
        take.recorder.pause();
        show(take.box, 'paused');
    };
    const resume = () => {
        take.since = performance.now();
        take.recorder.resume();
        show(take.box, 'recording');
    };

    // Wiring ------------------------------------------------------------------------
    const boxOf = el => el instanceof Element ? el.closest('[data-recorder]') : null;
    const recipeOf = box => box.closest('[data-voice-sheet]')?.dataset.voiceSheet ?? '';

    document.addEventListener('click', e => {
        const box = boxOf(e.target);
        if (!box) return;
        if (e.target.closest('[data-recorder-toggle]')) {
            if (!take) start(box, recipeOf(box));
            else if (take.recorder.state === 'recording') pause();
            else resume();
        } else if (e.target.closest('[data-recorder-stop]')) {
            stop(take);
        } else if (e.target.closest('[data-recorder-again]')) {
            $('[data-recorder-preview]', box).pause();
            $('[data-recorder-file]', box).value = '';
            $('[data-recorder-time]', box).textContent = clock(0);
            say(box, '');
            show(box, 'idle');
        }
    });

    document.addEventListener('change', e => {
        const input = e.target;
        if (!(input instanceof HTMLInputElement) || !input.files) return;
        if (input.matches('[data-recorder-file]') && input.files.length) finish(boxOf(input), input.files[0]);
        input.closest('.voice__photo')?.toggleAttribute('data-chosen', input.files.length > 0);
    });

    // Closing the sheet by a stray tap must not record on unseen, nor lose anything.
    document.addEventListener('toggle', e => {
        if (e.newState === 'closed' && take && e.target.contains?.(take.box)) pause();
    }, true);

    // Another app comes to the front, and this one may never be opened again.
    document.addEventListener('visibilitychange', () => {
        if (document.hidden && take?.recorder.state === 'recording') take.recorder.requestData();
    });

    const init = async () => {
        if (take && !take.box.isConnected) stop(take);
        const sheet = $('[data-voice-sheet]', document);
        const box = sheet && $('[data-recorder]', sheet);
        if (!box || take?.box === box) return;
        const recipe = sheet.dataset.voiceSheet;
        if (sheet.hasAttribute('data-voice-stored')) {
            sheet.removeAttribute('data-voice-stored');
            // Out of the address first: opening it again must not drop a newer recording.
            const url = new URL(location.href);
            url.searchParams.delete('voice');
            history.replaceState(history.state, '', url);
            await drop(recipe);
        }
        $('[data-recorder-file]', box).value = '';
        say(box, '');
        show(box, 'idle');
        const parts = await quietly(inParts('readonly', store => store.getAll(allOf(recipe))));
        if (!parts?.length || !box.isConnected || box.dataset.state !== 'idle' || take) return;
        const last = parts[parts.length - 1];
        finish(box, new Blob(parts.map(p => p.data), { type: last.type }), last.seconds);
        say(box, box.dataset.textFound);
    };

    window.Blazor?.addEventListener('enhancedload', init);
    init();
})();
