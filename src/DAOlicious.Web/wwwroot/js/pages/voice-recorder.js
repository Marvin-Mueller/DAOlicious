// Recording someone who tells a recipe (docs/features/family-voices.md): Components/UI/VoiceRecorder.razor
// inside a form. The browser's own MediaRecorder makes the file and puts it into the form's file
// field "audio", so the form is sent like any other. Loaded with the page (js/page-scripts.js).
//  - Every few seconds the part recorded so far goes into IndexedDB, on this device only. It is
//    dropped once the server has stored the recording; until then a closed app, a call or a lost
//    connection costs nothing: the sheet offers it again.
//  - Closing the sheet pauses, leaving the recipe ends the recording and frees the microphone.
//  - [data-voice-of] names household and recipe. Parts are kept under that name, so neither another
//    recipe nor another household on this device is ever offered them.
//  - On "Erzählen" (TellPage.razor) no form sends the recording: it stays on the device under the
//    name of the page. js/pages/tell.js hears of it through the event dao:voice, and asks
//    dao.recorded when it starts later than this script.
//  - A told recipe opened after saving says what became of its recording (data-told-taken,
//    data-told-left): only when the recipe has it, or nobody wants it, does the device drop its copy.
//  - Each recording has its own id, and only the one that was sent is dropped once stored: a slow
//    upload may be answered while the next recording is already under way.
(() => {
    const $ = (sel, root) => root.querySelector(sel);
    const partMs = 2000;
    // MP4 first: every browser plays it; WebM is for those that cannot record MP4.
    const types = ['audio/mp4', 'audio/webm;codecs=opus', 'audio/webm'];

    const parts = window.dao.voiceParts; // js/voice-parts.js
    // Which recording was sent last. Kept over a reload: the answer may come with a whole new page.
    const sentKey = 'dao-voice-sent';
    const sentId = () => { try { return Number(sessionStorage.getItem(sentKey)); } catch { return 0; } };
    const remember = id => { try { sessionStorage.setItem(sentKey, id); } catch { /* it is offered once more */ } };

    // The recording under way: one at a time, for the recipe it was started on.
    let take = null;
    let starting = false;
    let finished = null; // { box, of, id, blob } whose form holds a recording that is not saved yet
    const clock = seconds => `${Math.floor(seconds / 60)}:${String(Math.floor(seconds % 60)).padStart(2, '0')}`;
    const elapsed = () => take.before + (take.since ? (performance.now() - take.since) / 1000 : 0);
    const shownOf = () => $('[data-voice-of]', document)?.dataset.voiceOf;
    const maxBytes = box => Number(box.dataset.maxBytes);

    const canRecord = () => typeof MediaRecorder === 'function' && !!navigator.mediaDevices?.getUserMedia;
    // In a sheet it has to be open; on a page of its own it always is.
    const isOpen = box => box.isConnected && box.closest('[popover]')?.matches(':popover-open') !== false;
    window.dao.recorded = box => finished?.box === box && finished.of === shownOf() ? finished : null;
    const tell = (box, take) => box.dispatchEvent(new CustomEvent('dao:voice', { bubbles: true, detail: take }));

    const show = (box, state) => {
        box.dataset.state = state;
        const button = $('[data-recorder-toggle]', box);
        button.setAttribute('aria-label', { recording: box.dataset.textPause, paused: box.dataset.textResume }[state] ?? box.dataset.textRecord);
        $('[data-recorder-live]', box).hidden = state === 'done' || !canRecord();
        $('[data-recorder-result]', box).hidden = state !== 'done';
        // Enter in the name field must not send the form without the recording under way either.
        const form = box.closest('form');
        if (!form) return;
        $('.recorder-save', form).disabled = state === 'recording' || state === 'paused';
        // The browser then asks in the open sheet, where a chosen photo stays; the server would refuse and lose it.
        $('[name="by"]', form).required = state === 'idle';
    };
    const showTime = (box, seconds) => { $('[data-recorder-time]', box).textContent = clock(seconds); };
    const say = (box, text) => { $('[data-recorder-status]', box).textContent = text ?? ''; };

    // Shows a finished recording and puts it into the form.
    const finish = (box, of, id, blob) => {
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
        finished = { box, of, id, blob };
        show(box, 'done');
        tell(box, { id, blob });
    };

    // Without a form the device's copy is the only way on: a recording it could not keep ends with this page.
    const warnUnkept = async (box, id, kept) => {
        if (box.closest('form') || (await Promise.all(kept)).every(Boolean)) return;
        if (finished?.box === box && finished.id === id) say(box, box.dataset.textUnkept);
    };

    const clear = box => {
        finished = null;
        $('[data-recorder-preview]', box).pause();
        $('[data-recorder-file]', box).value = '';
        showTime(box, 0);
        say(box, '');
        show(box, 'idle');
        tell(box, null);
    };

    // The system lets the screen sleep again whenever the app was in the background.
    const keepAwake = async now => {
        let lock = null;
        try { lock = await navigator.wakeLock?.request('screen'); } catch { /* the screen may sleep */ }
        if (take !== now) { lock?.release(); return; }
        now.wake?.release();
        now.wake = lock;
    };

    const letGo = now => {
        if (take !== now) return;
        clearInterval(now.timer);
        now.wake?.release();
        take = null;
    };

    const start = async (box, of) => {
        if (starting) return;
        starting = true;
        say(box, '');
        let stream = null;
        try {
            stream = await navigator.mediaDevices.getUserMedia({ audio: { channelCount: 1, autoGainControl: true, noiseSuppression: true } });
            // Closed or gone to another recipe while the browser asked: never record unseen.
            const wanted = () => isOpen(box) && shownOf() === of;
            if (wanted()) await parts.drop(of);
            if (wanted()) record(box, of, stream);
        } catch {
            say(box, box.dataset.textDenied);
        } finally {
            starting = false;
            if (take?.stream !== stream) stream?.getTracks().forEach(t => t.stop());
        }
    };

    const record = (box, of, stream) => {
        const mimeType = types.find(t => MediaRecorder.isTypeSupported(t));
        const recorder = new MediaRecorder(stream, { mimeType, audioBitsPerSecond: 64000 });
        const pieces = [];
        const kept = [];
        let size = 0;
        const id = Date.now();
        const now = { box, of, stream, recorder, before: 0, since: performance.now(), wake: null, timer: 0 };
        recorder.ondataavailable = e => {
            if (!e.data.size) return;
            pieces.push(e.data);
            size += e.data.size;
            kept.push(parts.put(of, id, pieces.length, e.data, recorder.mimeType));
            // A browser may record at a higher rate than asked: end while the file can still be stored.
            if (size > maxBytes(box) * 0.95) stop(now);
        };
        recorder.onstop = () => {
            letGo(now); // the browser may end it on its own
            stream.getTracks().forEach(t => t.stop());
            // Another recipe's form by now: the parts on the device wait for this one.
            if (!box.isConnected || shownOf() !== of) return;
            if (pieces.length) {
                finish(box, of, id, new Blob(pieces, { type: recorder.mimeType }));
                warnUnkept(box, id, kept);
            } else show(box, 'idle');
        };
        // A call or another app took the microphone: keep what there is.
        stream.getAudioTracks()[0].onended = () => stop(now);
        recorder.start(partMs);
        take = now;
        show(box, 'recording');
        now.timer = setInterval(() => {
            showTime(box, elapsed());
            if (elapsed() >= Number(box.dataset.maxSeconds)) stop(now);
        }, 250);
        keepAwake(now);
    };

    const stop = which => {
        if (!which || take !== which) return;
        letGo(which);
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
        keepAwake(take);
    };

    // Wiring ------------------------------------------------------------------------
    const boxOf = el => el instanceof Element ? el.closest('[data-recorder]') : null;

    // js/app.js marks the form while it is on its way, and frees it when sending failed.
    const isSending = box => box.closest('form')?.getAttribute('aria-busy') === 'true';

    document.addEventListener('submit', e => {
        const box = $('[data-recorder]', e.target);
        // Only a person, no recording: 0 stands for none, so nothing on the device is dropped for it.
        if (box && isSending(box)) remember(finished?.box === box ? finished.id : 0);
    }, true);

    document.addEventListener('click', e => {
        const box = boxOf(e.target);
        if (!box) return;
        if (e.target.closest('[data-recorder-toggle]')) {
            if (!take) start(box, shownOf());
            else if (take.recorder.state === 'recording') pause();
            else resume();
        } else if (e.target.closest('[data-recorder-stop]')) {
            stop(take);
        } else if (e.target.closest('[data-recorder-again]') && !isSending(box)) {
            // Thrown away for good: else it would come back, and be saved under the next name.
            if (finished) parts.dropOne(finished.of, finished.id);
            clear(box);
        }
    });

    document.addEventListener('change', e => {
        const input = e.target;
        if (!(input instanceof HTMLInputElement) || !input.files) return;
        if (input.matches('[data-recorder-file]') && input.files.length) {
            const box = boxOf(input);
            if (input.files[0].size > maxBytes(box)) {
                clear(box);
                say(box, box.dataset.textLarge);
            } else {
                say(box, '');
                const id = Date.now();
                // No form takes a told recipe's file along: like a recording it waits on the device.
                const of = shownOf();
                const file = input.files[0];
                const kept = box.closest('form') ? [] : [parts.drop(of).then(() => parts.put(of, id, 1, file, file.type))];
                finish(box, of, id, file);
                warnUnkept(box, id, kept);
            }
        }
        input.closest('.voice__photo')?.toggleAttribute('data-chosen', input.files.length > 0);
    });

    // Closing the sheet by a stray tap must not record on unseen, nor lose anything.
    document.addEventListener('toggle', e => {
        if (e.newState === 'closed' && take && e.target.contains?.(take.box)) pause();
    }, true);

    document.addEventListener('visibilitychange', () => {
        if (take?.recorder.state !== 'recording') return;
        // Another app comes to the front, and this one may never be opened again.
        if (document.hidden) take.recorder.requestData();
        else keepAwake(take);
    });

    const dropFromAddress = (...names) => {
        const url = new URL(location.href);
        names.forEach(name => url.searchParams.delete(name));
        history.replaceState(history.state, '', url);
    };

    // What became of the told recordings that still wait on this device. Only one the recipe has, or nobody
    // wants, is dropped here. One the recipe did not get goes to its sheet; one whose draft is gone or was
    // never read goes back to "Erzählen", which offers it again. "opened" is the page's own name for its
    // recordings (a recipe, or "Erzählen"): true when it got one.
    const settle = async ({ toldOf, tellOf }, id, state, recipe, opened) => {
        let isHere = false;
        // "Speichern" before the check page's script ran leaves it under the name of "Erzählen".
        for (const from of [toldOf, tellOf]) {
            if (state === 'taken') await parts.dropOne(from, id);
            else if (state === 'left') isHere = (!!(await parts.move(from, recipe, id))?.length && recipe === opened) || isHere;
            else if ((state === 'gone' || state === 'failed') && from !== tellOf) {
                isHere = (!!(await parts.move(from, tellOf, id))?.length && tellOf === opened) || isHere;
            }
        }
        return isHere;
    };
    // The address of a recipe just saved says it at once (TellEndpoints.AfterSave).
    const settleOpened = async (mark, of) => {
        const { toldTaken, toldLeft } = mark.dataset;
        if (!toldTaken && !toldLeft) return false;
        delete mark.dataset.toldTaken;
        delete mark.dataset.toldLeft;
        dropFromAddress('told', 'told-left');
        return settle(mark.dataset, Number(toldTaken || toldLeft), toldTaken ? 'taken' : 'left', of, of);
    };
    // Saving runs in the background, so many a person never comes by that address: the server is asked.
    const settleOthers = async (mark, of) => {
        const { toldOf, toldAsk } = mark.dataset;
        if (!toldOf) return false;
        let isHere = false;
        for (const id of await parts.ids(toldOf)) {
            try {
                const { state, recipe } = await (await fetch(`${toldAsk}/${id}`)).json();
                const to = recipe && `${of.slice(0, of.indexOf('/'))}/${recipe}`;
                isHere = await settle(mark.dataset, id, state, to, of) || isHere;
            } catch { /* offline: the next recipe page asks again */ }
        }
        return isHere;
    };

    // A recording kept on the device for this page: into the empty recorder.
    const offer = async (box, of) => {
        const found = await parts.newest(of);
        if (!found || !box.isConnected || shownOf() !== of || box.dataset.state !== 'idle' || take || starting) return false;
        finish(box, of, found.id, found.blob);
        say(box, box.dataset.textFound);
        return true;
    };
    // The recipe came without its voice: say so, in the sheet that has it, unless the page already does.
    const point = (box, mark) => {
        if (mark.dataset.toldQuiet === undefined && !document.querySelector(':popover-open')) box.closest('[popover]')?.showPopover();
    };

    // After every page change and refresh: the server's markup knows nothing of the state here.
    const init = async () => {
        const mark = $('[data-voice-of]', document);
        const of = mark?.dataset.voiceOf;
        const box = $('[data-recorder]', document);
        if (take && (take.of !== of || take.box !== box)) stop(take);
        if (!mark) return;
        const opened = settleOpened(mark, of);
        const stored = mark.hasAttribute('data-voice-stored');
        if (stored) {
            mark.removeAttribute('data-voice-stored');
            const id = sentId();
            if (!take && (!finished || finished.id === id)) {
                finished = null;
                // The next voice may be someone else's: name and photo start empty again.
                const form = box?.closest('form');
                form?.reset();
                form?.querySelector('[data-chosen]')?.removeAttribute('data-chosen');
            }
            // Out of the address first: opening it again must not drop a newer recording.
            dropFromAddress('voice');
            await parts.dropOne(of, id);
        }
        if (!box?.isConnected || shownOf() !== of) return;
        if (take) {
            show(box, take.recorder.state === 'recording' ? 'recording' : 'paused');
            showTime(box, elapsed());
            return;
        }
        if (finished?.box === box && finished.of === of && $('[data-recorder-file]', box).files.length) {
            show(box, 'done');
            return;
        }
        clear(box);
        const isLeft = await opened;
        if (await offer(box, of) && isLeft) point(box, mark);
        if (await settleOthers(mark, of) && await offer(box, of)) point(box, mark);
    };

    window.Blazor?.addEventListener('enhancedload', init);
    init();
})();
