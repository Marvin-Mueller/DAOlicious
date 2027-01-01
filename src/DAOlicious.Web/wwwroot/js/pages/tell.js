// "Erzählen" (TellPage.razor, docs/features/family-voices.md): next to the finished recording the
// words are typed, dictated or written down by the device itself (js/pages/speech-worker.js).
//  - The model is loaded only after a tap that names its size; once it is here, writing starts by itself.
//  - The words so far are kept with the recording's id: a closed app goes on where it stopped.
//  - A browser closes a page that takes too much memory. The next visit notices it and offers
//    typing instead, or another try. A window that is still writing holds a lock: that one is not closed.
(() => {
    const wordsKey = 'dao-tell-words';
    const busyKey = 'dao-tell-busy';
    const weakKey = 'dao-tell-weak';
    const rate = 16000;
    const stored = {
        get: key => { try { return JSON.parse(localStorage.getItem(key)); } catch { return null; } },
        set: (key, value) => { try { localStorage.setItem(key, JSON.stringify(value)); } catch { /* only for a closed app */ } },
        drop: key => { try { localStorage.removeItem(key); } catch { /* nothing kept */ } },
    };
    const $ = (sel, root = document) => root.querySelector(sel);
    const box = () => $('[data-tell]');
    const languages = { en: 'english', es: 'spanish' };

    let take = null;    // { id, blob } the finished recording
    let writing = null; // { worker, wake, free } while the device writes
    let known = null;   // the page's element, to notice a new one
    let noticed = Promise.resolve(); // whether an earlier page was closed while writing is known

    const say = (el, text) => { $('[data-tell-status]', el).textContent = text ?? ''; };
    const field = el => $('[data-tell-text]', el);
    const keep = (el, at) => {
        if (!take) return;
        const before = stored.get(wordsKey);
        stored.set(wordsKey, { at: 0, ...(before?.id === take.id && before), id: take.id, text: field(el).value, ...(at !== undefined && { at }) });
    };
    const isHere = async base => {
        try { return (await (await caches.open('dao-speech')).keys()).some(r => r.url.includes(`${base}/`) && r.url.includes('decoder')); } catch { return false; }
    };

    const show = async el => {
        const { speech } = el.dataset;
        const isWeak = stored.get(weakKey) === speech;
        const isOpen = !!take && !!speech && !writing && !isWeak && !stored.get(wordsKey)?.done;
        $('[data-tell-offer]', el).hidden = !isOpen;
        $('[data-tell-progress]', el).hidden = !writing;
        $('[data-tell-send]', el).hidden = !!writing;
        const isRefused = !!take && !!speech && !writing && isWeak;
        $('[data-tell-retry]', el).hidden = !isRefused;
        if (isRefused) say(el, el.dataset.textWeak);
        if (isOpen) $('[data-tell-size]', el).hidden = await isHere(speech);
    };

    // Whisper hears 30 seconds at a time: cut at the quietest moment of the last ten.
    const cut = (sound, from) => {
        const end = from + 29 * rate;
        if (end >= sound.length) return sound.length;
        const step = rate / 5;
        let best = end;
        let least = Infinity;
        for (let at = from + 19 * rate; at + step <= end; at += step) {
            const loud = loudness(sound, at, at + step);
            if (loud < least) { least = loud; best = at + step / 2; }
        }
        return best;
    };
    const loudness = (sound, from, to) => {
        let sum = 0;
        for (let i = from; i < to; i++) sum += sound[i] * sound[i];
        return Math.sqrt(sum / (to - from));
    };
    const decode = async blob => {
        const heard = await new OfflineAudioContext(1, 1, rate).decodeAudioData(await blob.arrayBuffer());
        return heard.getChannelData(0);
    };

    const stop = () => {
        if (!writing) return;
        writing.worker.terminate();
        writing.wake?.release();
        writing.free?.();
        writing = null;
        stored.drop(busyKey);
    };

    // The worker answers one message with one final message; loading reports in between.
    const ask = (worker, message, transfer, onLoaded) => new Promise((resolve, reject) => {
        worker.onerror = () => reject(new Error('worker'));
        worker.onmessage = ({ data }) => {
            if (data.loaded !== undefined) onLoaded?.(data.loaded);
            else if (data.failed) reject(new Error(data.failed));
            else resolve(data);
        };
        worker.postMessage(message, transfer);
    });

    const add = (el, text) => {
        const area = field(el);
        const room = area.maxLength - area.value.length - 1;
        const end = area.value.length;
        // "preserve": someone may be correcting the first lines already.
        if (text.length > room) return false;
        if (text) area.setRangeText((end ? ' ' : '') + text, end, end, 'preserve');
        return true;
    };

    // The system lets go of the screen whenever the app was in the background.
    const keepAwake = async mine => {
        let lock = null;
        try { lock = await navigator.wakeLock?.request('screen'); } catch { /* the screen may sleep */ }
        if (writing !== mine) { lock?.release(); return; }
        mine.wake?.release();
        mine.wake = lock;
    };

    // Held by the page that writes, and gone with it however it ends.
    const lockName = 'dao-tell';
    const hold = mine => navigator.locks?.request(lockName, { mode: 'shared' },
        () => writing === mine ? new Promise(resolve => { mine.free = resolve; }) : null).catch(() => { /* only for other windows */ });
    const isWritingElsewhere = async () => {
        try { return (await navigator.locks.query()).held.some(l => l.name === lockName); } catch { return false; }
    };
    const noticeClosed = async () => {
        const closed = stored.get(busyKey);
        if (!closed || await isWritingElsewhere()) return;
        stored.set(weakKey, closed);
        stored.drop(busyKey);
    };

    const write = async el => {
        if (writing || !take) return;
        const { speech, worker: address } = el.dataset;
        const mine = writing = { worker: new Worker(address, { type: 'module' }), wake: null, free: null };
        const bar = $('progress', el);
        bar.removeAttribute('value');
        say(el, '');
        hold(mine);
        stored.set(busyKey, speech);
        show(el);
        try {
            keepAwake(mine);
            const sound = await decode(take.blob);
            const lang = document.documentElement.lang.slice(0, 2);
            await ask(mine.worker, { base: speech, language: languages[lang] ?? 'german' }, [], part => { bar.value = part; });
            if (writing !== mine) return;
            // Seconds times the rate is not always a whole sample (64.1 s): between two samples nothing is heard.
            let at = Math.round((stored.get(wordsKey)?.at ?? 0) * rate);
            while (at < sound.length) {
                bar.value = at / sound.length;
                const to = cut(sound, at);
                // In silence the model makes up words.
                if (loudness(sound, at, to) > 0.002) {
                    const piece = sound.slice(at, to);
                    const { text } = await ask(mine.worker, { sound: piece }, [piece.buffer]);
                    if (writing !== mine) return;
                    if (!add(el, text)) {
                        // Not done: with a shorter text, writing goes on from here.
                        stop();
                        say(el, el.dataset.textFull);
                        show(el);
                        return;
                    }
                }
                at = to;
                keep(el, at / rate);
            }
            keep(el);
            stored.set(wordsKey, { ...stored.get(wordsKey), done: true });
            stop();
            say(el, field(el).value ? '' : el.dataset.textNothing);
        } catch (error) {
            if (writing !== mine) return;
            console.warn('Writing down failed:', error);
            stop();
            say(el, el.dataset.textFailed);
        }
        show(el);
    };

    const hear = async (el, heard) => {
        stop();
        take = heard;
        await noticed;
        if (take !== heard) return;
        $('[data-tell-recording]', el).value = take?.id ?? 0;
        const before = stored.get(wordsKey);
        if (!take) {
            // A page just opened knows no recording yet; the one kept on the device may follow.
            field(el).value = '';
            say(el, '');
        } else if (before?.id === take.id) {
            if (!field(el).value) field(el).value = before.text;
        } else {
            keep(el);
            const { speech } = el.dataset;
            if (speech && stored.get(weakKey) !== speech && await isHere(speech)) { write(el); return; }
        }
        show(el);
    };
    document.addEventListener('dao:voice', e => {
        const el = e.target.closest('[data-tell]');
        if (el) hear(el, e.detail);
    });

    document.addEventListener('click', e => {
        const el = e.target instanceof Element ? e.target.closest('[data-tell]') : null;
        if (!el) return;
        if (e.target.closest('[data-tell-retry]')) { stored.drop(weakKey); write(el); }
        if (e.target.closest('[data-tell-write]')) write(el);
        if (e.target.closest('[data-tell-stop]')) { stop(); say(el, ''); show(el); }
    });
    document.addEventListener('input', e => {
        if (e.target instanceof Element && e.target.matches('[data-tell-text]')) keep(e.target.closest('[data-tell]'));
    });

    // Left in the background a phone may close the app for its own reasons: that says nothing about the device.
    document.addEventListener('visibilitychange', () => {
        if (!writing) return;
        if (document.hidden) { stored.drop(busyKey); return; }
        stored.set(busyKey, box()?.dataset.speech);
        keepAwake(writing);
    });
    addEventListener('pagehide', () => { if (writing) stored.drop(busyKey); });

    const init = () => {
        const el = box();
        if (el === known) {
            // The same page again, after a refused post: the words are still there.
            if (el && take && !field(el).value) field(el).value = stored.get(wordsKey)?.text ?? '';
            return;
        }
        known = el;
        stop();
        take = null;
        if (!el) return;
        noticed = noticeClosed();
        // The recorder may have found the kept recording before this script was here to hear of it.
        const recorded = window.dao.recorded?.($('[data-recorder]', el));
        if (recorded) hear(el, recorded);
    };
    window.Blazor?.addEventListener('enhancedload', init);
    init();
})();
