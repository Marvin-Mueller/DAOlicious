// Barcode camera of the shopping list's scan sheet (ADR 0032 item 8) and of the page that scans
// anything (ADR 0095, [data-scan-any]; its other ways in are js/pages/scan-any.js).
// When the sheet opens on its first step, or the page shows, the back camera starts and a frame is read
// about every 150 ms: with the native BarcodeDetector where the browser has one, otherwise
// with the self-hosted ZXing reader in /lib/barcode/ (loaded only now, never from a CDN).
// The image never leaves the phone: only the number goes into the form, which is submitted
// like a typed one. The stream stops when the sheet closes, the page hides or a code is sent;
// it goes on when the code could not be sent (no connection).
// The camera area never disappears: without a picture it shows why (ScanCamera.razor, `data-state`).
// After a refusal the page does not ask again by itself; a tap on the button does.
(() => {
    const formats = ['ean_13', 'ean_8', 'upc_a', 'upc_e'];
    const zxingFormats = ['EAN13', 'EAN8', 'UPCA', 'UPCE'];
    const intervalMs = 150;
    let stream = null;
    let timer = null;
    let detect = null;
    // Every start and stop gets a new generation; an older start that is still waiting for
    // the camera sees it lost and stops its own stream instead of taking over (a re-render
    // fires both `toggle` and `enhancedload`, so two starts overlap).
    let generation = 0;
    let startingFor = null;
    // Asked, but no picture yet: from then on a button offers to ask again. A question of the phone
    // may still be open, and the picture replaces the button whenever it comes.
    const patienceMs = 4000;
    let patience = null;
    // What the area showed last: a re-render puts the server's "waiting" back.
    let shown = 'waiting';
    const troubles = ['refused', 'blocked', 'none', 'failed'];
    // Nobody reads and answers a question this fast: the browser refused without asking.
    const answerMs = 500;
    const refusedKey = 'dao-camera-refused';
    const wasRefused = () => { try { return localStorage.getItem(refusedKey) !== null; } catch { return false; } };
    const keepRefusal = refused => {
        try { if (refused) localStorage.setItem(refusedKey, '1'); else localStorage.removeItem(refusedKey); } catch { /* asks again next time */ }
    };
    // Allowed meanwhile in the settings: no question would come.
    const isAllowed = async () => {
        try { return (await navigator.permissions.query({ name: 'camera' })).state === 'granted'; } catch { return false; }
    };
    const apple = () => /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    // Whose entry in the phone's settings holds the camera, or null where the browser itself does.
    // On an iPhone every browser has its own; the home-screen app follows Safari's.
    const appleBrowsers = [['CriOS', 'Chrome'], ['FxiOS', 'Firefox'], ['EdgiOS', 'Edge'], ['OPT', 'Opera'], ['DuckDuckGo', 'DuckDuckGo'], ['GSA', 'Google']];
    const settingOwner = () => {
        const agent = navigator.userAgent;
        const installed = navigator.standalone === true || matchMedia('(display-mode: standalone)').matches;
        if (!apple()) return installed && agent.includes('Android') ? 'DAOlicious' : null;
        if (installed) return 'Safari';
        const other = appleBrowsers.find(([mark]) => agent.includes(`${mark}/`));
        // A page shown inside another app: its name is not known.
        return other?.[1] ?? (agent.includes('Safari/') ? 'Safari' : '…');
    };
    // Codes the camera has read and tried, each with the number of frames since it was last seen.
    // A code that could not be sent is still in the picture: it must not be tried again with every
    // frame, only once the connection is back or the package was gone for a moment (about 2 s;
    // counted in frames, so one that is missed or a camera that pauses does not count as gone).
    const goneAfterFrames = 12;
    const tried = new Map();
    // The number the camera itself put into the field.
    let filled = null;
    // An empty or answered field blocks the camera only while someone may still be typing in it.
    const typingMs = 2500;
    let lastInput = -Infinity;

    const sheet = () => document.querySelector('[data-scan-sheet]');
    // The page has no sheet to open: it is there or it is not.
    const isShown = el => el.isConnected && (!el.hasAttribute('popover') || el.matches(':popover-open'));
    const fieldOf = form => form.elements.code ?? form.elements.text;

    // A photo of anything needs more than the 640 x 480 a browser hands out by default.
    const wishes = el => el.matches('[data-scan-any]')
        ? { facingMode: 'environment', width: { ideal: 1920 }, height: { ideal: 1440 } }
        : { facingMode: 'environment' };
    const maxReadSide = 1600; // a barcode needs no more, and every frame costs time
    // Books and magazines (ISBN, ISSN): the number beside a recipe, not a product.
    const isPrint = code => /^97[789]\d{10}$/.test(code);

    // 8-digit UPC-E to its 12-digit UPC-A (same rule as upce_to_upca in the ingest).
    const upceToUpca = code => {
        if (!/^[01]\d{7}$/.test(code)) return code;
        const [s, b, c] = [code[0], code.slice(1, 7), code[7]];
        const last = b[5];
        const middle = '012'.includes(last) ? b.slice(0, 2) + last + '0000' + b.slice(2, 5)
            : last === '3' ? b.slice(0, 3) + '00000' + b.slice(3, 5)
            : last === '4' ? b.slice(0, 4) + '00000' + b[4]
            : b.slice(0, 5) + '0000' + last;
        return s + middle + c;
    };

    const stop = () => {
        generation++;
        startingFor = null; // the start that lost may still wait for the camera; the next must not wait for it
        clearTimeout(timer);
        clearTimeout(patience);
        timer = null;
        stream?.getTracks().forEach(t => t.stop());
        stream = null;
    };

    const loadReader = () => window.ZXingWASM ? Promise.resolve(window.ZXingWASM) : new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = '/lib/barcode/zxing-reader.min.js';
        script.onload = () => resolve(window.ZXingWASM);
        script.onerror = reject;
        document.head.append(script);
    });

    // One function that returns [{ text, format }] for the current video frame.
    const makeDetector = async () => {
        if ('BarcodeDetector' in window) {
            try {
                const supported = await window.BarcodeDetector.getSupportedFormats();
                const usable = formats.filter(f => supported.includes(f));
                if (usable.length > 0) {
                    const native = new window.BarcodeDetector({ formats: usable });
                    return async video => (await native.detect(video)).map(b => ({ text: b.rawValue, upce: b.format === 'upc_e' }));
                }
            } catch { /* fall back to the reader below */ }
        }
        const zxing = await loadReader();
        await zxing.prepareZXingModule({
            overrides: { locateFile: (path, prefix) => path.endsWith('.wasm') ? `/lib/barcode/${path}` : prefix + path },
            fireImmediately: true,
        });
        const canvas = document.createElement('canvas');
        const context = canvas.getContext('2d', { willReadFrequently: true });
        return async source => {
            const [fullW, fullH] = [source.videoWidth ?? source.width, source.videoHeight ?? source.height];
            if (!fullW || !fullH) return [];
            const scale = Math.min(1, maxReadSide / Math.max(fullW, fullH));
            const [w, h] = [Math.round(fullW * scale), Math.round(fullH * scale)];
            canvas.width = w;
            canvas.height = h;
            context.drawImage(source, 0, 0, w, h);
            const results = await zxing.readBarcodes(context.getImageData(0, 0, w, h), { formats: zxingFormats, maxNumberOfSymbols: 1 });
            return results.filter(r => r.isValid).map(r => ({ text: r.text, upce: r.format === 'UPCE' }));
        };
    };

    const codeOf = hit => hit?.upce ? upceToUpca(hit.text) : hit?.text;

    // The product barcode in a chosen or pasted photo, or null (js/pages/scan-any.js).
    window.dao.readBarcode = async source => {
        detect ??= await makeDetector();
        const code = (await detect(source)).map(codeOf).find(c => /^\d{8,14}$/.test(c) && !isPrint(c));
        return code ?? null;
    };

    // The submit listener below stops the camera, but only for a submit that is really sent.
    const submit = (form, code) => {
        tried.set(code, 0);
        fieldOf(form).value = filled = code;
        navigator.vibrate?.(30);
        form.requestSubmit();
    };

    const countFrame = code => {
        for (const [old, missed] of tried) {
            if (old === code) tried.set(old, 0);
            else if (missed + 1 >= goneAfterFrames) tried.delete(old);
            else tried.set(old, missed + 1);
        }
    };

    // The person is typing a number, or one they typed is still waiting: the camera must not
    // replace it, or the answer would be for another product than the one they asked about.
    // `defaultValue` is a number the server has already answered (a wrong check digit).
    const isTyped = form => {
        const input = fieldOf(form);
        const waiting = !['', input.defaultValue, filled].includes(input.value);
        return waiting || (input === document.activeElement && performance.now() - lastInput < typingMs);
    };

    const scanLoop = (video, form, mine) => {
        timer = setTimeout(async () => {
            if (!stream || mine !== generation) return;
            try {
                const [hit] = await detect(video);
                // Stopped while this frame was read (another product was tapped): its code comes too late.
                if (mine !== generation) return;
                const code = codeOf(hit);
                countFrame(code);
                if (/^\d{8,14}$/.test(code) && !(form.closest('[data-scan-any]') && isPrint(code)) && !tried.has(code) && !isTyped(form)) submit(form, code);
            } catch { /* a frame that cannot be read: try the next one */ }
            if (stream && mine === generation) scanLoop(video, form, mine);
        }, intervalMs);
    };

    const setUpTorch = (view, track) => {
        const torch = view.querySelector('[data-scan-torch]');
        const caps = track.getCapabilities?.() ?? {};
        if (!torch || !caps.torch) return;
        torch.hidden = false;
        torch.setAttribute('aria-pressed', String(track.getSettings?.().torch === true));
        torch.onclick = async () => {
            const on = torch.getAttribute('aria-pressed') !== 'true';
            try {
                await track.applyConstraints({ advanced: [{ torch: on }] });
                torch.setAttribute('aria-pressed', String(on));
            } catch { torch.hidden = true; }
        };
    };

    // Enhanced navigation parses the next page in a document of its own and moves the nodes over.
    // iOS 27 plays a camera stream in a <video> born there but never paints it (WebKit bugs
    // 320979 and 323213): the stream gets a copy that this page's document made itself.
    const ownVideo = video => {
        const copy = document.importNode(video, true);
        copy.muted = true; // a copied `muted` attribute alone does not mute
        video.replaceWith(copy);
        return copy;
    };

    // Reads codes from the running picture, once per stream. On the page for anything the picture still
    // takes photos without the reader, and the next start tries to load it again.
    let readingFor = null;
    const read = async (el, video, form, mine) => {
        if (el.dataset.scanAny === 'recipe') return; // a barcode beside a recipe means nothing there
        if (timer !== null || readingFor === mine) return;
        readingFor = mine;
        try {
            detect ??= await makeDetector();
            if (mine === generation && isShown(el)) scanLoop(video, form, mine);
        } catch {
            if (mine !== generation || el.matches('[data-scan-any]')) return;
            stop();
            show(el, 'failed');
        } finally {
            if (readingFor === mine) readingFor = null;
        }
    };

    const showConnection = () =>
        sheet()?.querySelector('[data-scan-offline]')?.toggleAttribute('hidden', navigator.onLine);

    const show = (el, state) => {
        shown = state;
        const view = el.querySelector('[data-scan-view]');
        if (!view) return;
        view.dataset.state = state;
        view.querySelector('[data-scan-nocam]')?.toggleAttribute('hidden', !troubles.includes(state));
        const owner = settingOwner();
        view.querySelector('[data-scan-setting]')?.toggleAttribute('hidden', owner === null);
        view.querySelector('[data-scan-browser]')?.toggleAttribute('hidden', owner !== null);
        const name = view.querySelector('[data-scan-owner]');
        if (name && owner !== null) name.textContent = owner;
    };

    const troubleOf = (error, asked, tapped) => {
        if (error?.name === 'NotFoundError') return 'none';
        if (error?.name !== 'NotAllowedError') return 'failed';
        if (asked) return 'refused';
        return tapped || shown === 'blocked' ? 'blocked' : 'refused';
    };

    // `tapped`: the person asks for the camera. Then nothing may be awaited before getUserMedia,
    // because Safari asks again after a refusal only within the tap itself.
    const start = async (el, tapped = false) => {
        const view = el.querySelector('[data-scan-view]');
        const form = el.querySelector('[data-scan-form]');
        showConnection();
        if (!view || !form) return;
        if (document.visibilityState === 'hidden') return; // `visibilitychange` starts it on return
        if (!navigator.mediaDevices?.getUserMedia || !window.isSecureContext) {
            show(el, 'none');
            return;
        }
        let video = view.querySelector('video');
        // Already live: a re-render only put the server's markup back.
        if (stream && video.srcObject === stream) {
            show(el, 'live');
            setUpTorch(view, stream.getVideoTracks()[0]);
            if (video.paused) video.play().catch(() => { /* the next opening starts it anew */ });
            read(el, video, form, generation);
            return;
        }
        if (startingFor === video && !tapped) { show(el, shown); return; }
        if (!tapped && wasRefused()) {
            show(el, shown === 'blocked' ? shown : 'refused');
            const before = generation;
            if (!await isAllowed() || before !== generation || !isShown(el)) return;
        }
        stop();
        video = ownVideo(video);
        const mine = generation;
        const lost = () => mine !== generation || !isShown(el);
        startingFor = video;
        show(el, !tapped && troubles.includes(shown) ? shown : 'waiting');
        patience = setTimeout(() => { if (startingFor === video && shown === 'waiting') show(el, 'idle'); }, patienceMs);
        const askedAt = performance.now();
        let own = null;
        try {
            own = await navigator.mediaDevices.getUserMedia({ video: wishes(el), audio: false });
            keepRefusal(false);
            if (lost()) {
                own.getTracks().forEach(t => t.stop());
                // Left while the phone was asking: the yes counts for the area that shows now.
                const now = openCameraSheet();
                if (now && !stream && startingFor === null) start(now);
                return;
            }
            stream = own;
            video.srcObject = stream;
            await video.play();
            if (lost()) return;
            clearTimeout(patience);
            show(el, 'live');
            setUpTorch(view, stream.getVideoTracks()[0]);
        } catch (error) {
            if (mine !== generation) { own?.getTracks().forEach(t => t.stop()); return; }
            stop();
            const asked = performance.now() - askedAt > answerMs;
            show(el, own ? 'failed' : troubleOf(error, asked, tapped));
            if (shown === 'refused' && asked) keepRefusal(true);
            // The tapped button was hidden meanwhile and lost the focus.
            if (tapped && document.activeElement === document.body) {
                [...view.querySelectorAll('[data-scan-ask]')].find(b => b.checkVisibility())?.focus({ preventScroll: true });
            }
            return;
        } finally {
            if (startingFor === video) startingFor = null;
        }
        read(el, video, form, mine);
    };

    // The open sheet on its camera step, if there is one.
    const openCameraSheet = () => {
        const el = sheet();
        return el && !window.dao.scanPaused && isShown(el) && el.querySelector('[data-scan-view]') ? el : null;
    };

    // What was pasted is shown instead of the picture, or put away again (js/pages/scan-any.js).
    document.addEventListener('dao:scan-paused', () => {
        const el = openCameraSheet();
        if (el) start(el); else stop();
    });

    // Opening starts the camera; closing stops it and takes the step out of the address,
    // so a later re-render of the list does not open the sheet again.
    document.addEventListener('toggle', e => {
        const el = e.target;
        if (!(el instanceof HTMLElement) || !el.matches('[data-scan-sheet]')) return;
        if (e.newState === 'open') {
            start(el);
            return;
        }
        stop();
        tried.clear();
        // An in-place re-render closes and reopens the sheet in one go: only a sheet that is
        // still closed afterwards was closed by the person.
        setTimeout(() => {
            if (sheet()?.matches(':popover-open')) return;
            // A number left in the field would keep the camera from reading next time.
            el.querySelector('[data-scan-form]')?.reset();
            const url = new URL(location.href);
            if (!url.searchParams.has('scan')) return;
            ['scan', 'job', 'invalid', 'wait'].forEach(k => url.searchParams.delete(k));
            history.replaceState(history.state, '', url);
        }, 0);
    }, true);

    // js/app.js listens before this script and has already prevented a submit it does not send.
    document.addEventListener('submit', e => {
        if (e.defaultPrevented || !e.target.matches?.('[data-scan-form], [data-scan-recent], [data-scan-files]')) return;
        stop();
        // Sent with Enter the field would keep the focus, and the phone its keyboard over the answer.
        if (e.target.matches('[data-scan-form]')) fieldOf(e.target).blur();
    }, true);
    document.addEventListener('input', e => {
        if (e.target.matches?.('[data-scan-form] :is(input, textarea)')) lastInput = performance.now();
    });
    // Sent, but the server was not reached: the sheet stays on its camera step.
    window.addEventListener('dao:failed', () => {
        const el = openCameraSheet();
        if (el) start(el);
    });
    document.addEventListener('click', e => {
        if (!(e.target instanceof Element) || !e.target.closest('[data-scan-ask]')) return;
        const el = openCameraSheet();
        if (el) start(el, true);
    });
    window.addEventListener('offline', showConnection);
    window.addEventListener('online', () => {
        tried.clear();
        showConnection();
        // Without a connection the reader may not have loaded.
        const el = openCameraSheet();
        if (el && (stream || shown === 'failed')) start(el);
    });
    // Hidden (app switched, screen off): free the camera. Visible again with the sheet still
    // on its camera step: start it again, so the viewport does not stay black.
    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'hidden') { stop(); return; }
        const el = openCameraSheet();
        if (el) start(el);
    });
    // After an in-place re-render the sheet may already be open with a fresh camera step.
    window.Blazor?.addEventListener('enhancedload', () => {
        tried.clear();
        const el = openCameraSheet();
        if (el) start(el);
        else if (!sheet()?.querySelector('[data-scan-view]')) stop();
    });
    // Loaded on demand: the sheet may have been opened before this script arrived.
    const opened = openCameraSheet();
    if (opened) start(opened);
})();
