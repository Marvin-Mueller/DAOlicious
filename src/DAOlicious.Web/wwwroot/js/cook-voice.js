// Voice in the cooking mode (docs/features/voice-in-cooking-mode.md):
//  - "weiter", "zurück", "vorlesen", "Timer starten", ... drive the same actions as the
//    buttons (window.daoCook from js/cooking.js);
//  - recognition runs only on the device (processLocally). Where the browser cannot promise
//    that, the switch stays hidden; there is no fallback to a cloud service, ever;
//  - read-aloud uses only voices the browser marks as local (localService);
//  - "Neue Schritte vorlesen" reads each step the person moves to, per device,
//    off by default; it needs only a local voice, not recognition (works on the iPhone);
//  - off by default; listening stops when the page is hidden, the cooking mode is left,
//    while read-aloud speaks, and after 30 minutes without a command.
// The phrases per language come from the page (Locales, "|" between alternatives).
(() => {
    const $ = (sel, root = document) => root.querySelector(sel);
    const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];
    const introKey = 'dao-voice-intro';
    const autoKey = 'dao-voice-auto';
    const idleMs = 30 * 60_000;
    const actions = ['next', 'back', 'read', 'timer', 'plus', 'stop-timer', 'off'];

    // Matching (pure) ----------------------------------------------------------------
    // Lower case, no accents or punctuation, single spaces: "Nächster Schritt!" -> "nachster schritt".
    const fold = text => (text ?? '').normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()
        .replace(/[^\p{L}\p{N}]+/gu, ' ').trim();

    // The action whose phrase the transcript equals or ends with ("okay weiter" -> next);
    // the longest matching phrase wins ("Timer stoppen" before "Stopp"). Anything else: null.
    const matchCommand = (transcript, phrases) => {
        const said = fold(transcript);
        if (!said) return null;
        let best = null;
        let length = 0;
        for (const [action, list] of Object.entries(phrases)) {
            for (const phrase of list) {
                const p = fold(phrase);
                if (p && p.length > length && (said === p || said.endsWith(` ${p}`))) {
                    best = action;
                    length = p.length;
                }
            }
        }
        return best;
    };

    // Browser support ---------------------------------------------------------------
    const Recognition = () => [window.SpeechRecognition, window.webkitSpeechRecognition]
        .find(R => typeof R === 'function' && typeof R.available === 'function') ?? null;

    // "available", "downloadable" or "unavailable" for recognition on the device. Asked only
    // after a tap on the switch, never on page load: in some Chromium builds without a speech
    // engine this very call crashes the tab, and the cooking mode must never be at risk from
    // an optional feature.
    const availability = async lang => {
        const R = Recognition();
        if (!R) return 'unavailable';
        try {
            const state = await R.available({ langs: [lang], processLocally: true });
            return state === 'available' || state === 'downloadable' ? state : 'unavailable';
        } catch {
            return 'unavailable';
        }
    };

    const localVoice = lang => {
        const base = lang.slice(0, 2);
        const voices = window.speechSynthesis?.getVoices?.() ?? [];
        return voices.find(v => v.localService && v.lang?.replace('_', '-') === lang)
            ?? voices.find(v => v.localService && v.lang?.slice(0, 2) === base) ?? null;
    };

    // State -----------------------------------------------------------------------------
    const toggle = () => $('[data-voice-toggle]');
    const cook = () => window.daoCook;
    const data = () => toggle()?.dataset ?? {};
    let on = false;
    let rec = null;
    let speaking = false;
    let idle = 0;
    let restarts = [];
    let pillTimer = 0;

    const phrases = () => Object.fromEntries(actions.map(a => {
        const key = `say${a.replace(/(^|-)(\w)/g, (_, __, c) => c.toUpperCase())}`;
        return [a, (data()[key] ?? '').split('|').map(p => p.trim()).filter(Boolean)];
    }));
    const text = action => data()[`text${action.replace(/(^|-)(\w)/g, (_, __, c) => c.toUpperCase())}`] ?? '';

    const pill = (message, ms = 1500) => {
        const el = $('[data-voice-pill]');
        if (!el || !message) return;
        el.textContent = message;
        el.hidden = false;
        clearTimeout(pillTimer);
        pillTimer = setTimeout(() => { el.hidden = true; }, ms);
    };

    const showState = () => {
        const button = toggle();
        if (!button) return;
        button.setAttribute('aria-pressed', String(on));
        const label = on ? text('off') : text('on');
        button.setAttribute('aria-label', label);
        button.title = label;
    };

    // Listening -------------------------------------------------------------------------
    const stopListening = () => {
        const r = rec;
        rec = null;
        if (r) {
            r.onend = null;
            try { r.abort(); } catch { /* already stopped */ }
        }
    };

    const setOn = (value, message) => {
        on = value;
        clearTimeout(idle);
        if (on) {
            restarts = [];
            idle = setTimeout(() => setOn(false, text('paused')), idleMs);
            listen();
        } else {
            stopListening();
        }
        showState();
        if (message) pill(message, on ? 1500 : 4000);
    };

    const listen = () => {
        const R = Recognition();
        if (!on || rec || speaking || !R || document.visibilityState !== 'visible') return;
        // A recognizer that keeps ending at once (no microphone, broken engine) is given up
        // instead of restarted in a loop.
        const now = Date.now();
        restarts = restarts.filter(t => now - t < 10_000);
        restarts.push(now);
        if (restarts.length > 5) { setOn(false, text('paused')); return; }

        const r = new R();
        r.lang = data().lang ?? document.documentElement.lang;
        r.continuous = true;
        r.interimResults = false;
        try { r.processLocally = true; } catch { /* checked below */ }
        if (r.processLocally !== true) { setOn(false, text('cloud')); return; }
        r.onresult = e => {
            for (let i = e.resultIndex; i < e.results.length; i++) {
                const result = e.results[i];
                if (result.isFinal) handle(result[0]?.transcript ?? '');
            }
        };
        r.onerror = e => {
            if (e.error === 'not-allowed' || e.error === 'service-not-allowed') setOn(false, text('denied'));
            else if (e.error === 'language-not-supported' || e.error === 'network') setOn(false, text('cloud'));
        };
        r.onend = () => { rec = null; listen(); };
        rec = r;
        try { r.start(); } catch { rec = null; }
    };

    // Commands ----------------------------------------------------------------------------
    const handle = transcript => {
        const action = matchCommand(transcript, phrases());
        if (!action || !cook()) return;
        clearTimeout(idle);
        idle = setTimeout(() => setOn(false, text('paused')), idleMs);
        switch (action) {
            case 'next': cook().go(1); pill(text('next')); break;
            case 'back': cook().go(-1); pill(text('back')); break;
            case 'read': pill(text('read')); read(); break;
            case 'timer': pill(cook().startStepTimer() ? text('timer') : text('noTimer'), 2500); break;
            case 'plus': if (cook().plusMinute()) pill(text('plus')); break;
            case 'stop-timer': if (cook().stopTimer()) pill(text('stopTimer')); break;
            case 'off': setOn(false, text('stopped')); break;
        }
    };

    // Read-aloud ----------------------------------------------------------------------------
    const screenText = step => {
        if (!step) return '';
        const clean = t => (t ?? '').replace(/\s+/g, ' ').trim();
        // "Schritt 1 von 5, Teil 2 von 2": the dot between them is only drawn by CSS.
        const label = [...($('.cook-step__label', step)?.childNodes ?? [])].map(n => clean(n.textContent)).filter(Boolean).join(', ');
        const before = $$('[data-cook-portion]', step).map(el => clean(el.textContent)).join(' ');
        const body = clean($('.cook-step__text', step)?.textContent);
        const lines = $$('.cook-step__list .shop-item__body', step).map(el => clean(el.textContent)).filter(Boolean);
        const uses = lines.length ? `${data().textUses ?? ''}: ${lines.join(', ')}` : '';
        return [label, before, body, uses].filter(Boolean).map(t => /[.!?:]$/.test(t) ? t : `${t}.`).join(' ');
    };

    const read = () => {
        const lang = data().lang ?? document.documentElement.lang;
        const voice = localVoice(lang);
        const words = screenText(cook()?.currentStep());
        if (!voice || !words) return;
        window.speechSynthesis.cancel();
        const say = new SpeechSynthesisUtterance(words);
        say.voice = voice;
        say.lang = voice.lang;
        // Recognition pauses while the app speaks, so it does not hear itself.
        speaking = true;
        stopListening();
        const done = () => { speaking = false; listen(); };
        say.onend = done;
        say.onerror = done;
        window.speechSynthesis.speak(say);
    };

    // Wiring ------------------------------------------------------------------------------
    const switchOn = async () => {
        const R = Recognition();
        if (!R) return;
        const lang = data().lang;
        let state = await availability(lang);
        if (state === 'downloadable') {
            // The browser loads its own speech pack, once, onto the device (never from us).
            pill(text('download'), 4000);
            try { state = await R.install({ langs: [lang], processLocally: true }) ? 'available' : 'unavailable'; }
            catch { state = 'unavailable'; }
        }
        if (state !== 'available') {
            // Only over the internet here: say so once and put the switch away for this visit.
            const button = toggle();
            if (button) button.hidden = true;
            pill(text('cloud'), 4000);
            return;
        }
        setOn(true, text('listening'));
    };

    document.addEventListener('click', e => {
        if (e.target.closest?.('[data-voice-toggle]')) {
            if (on) { setOn(false, text('stopped')); return; }
            let seen = false;
            try { seen = localStorage.getItem(introKey) === '1'; } catch { /* ask again */ }
            const intro = $('[data-voice-intro]');
            if (!seen && intro?.showPopover) {
                intro.showPopover();
                return;
            }
            switchOn();
        } else if (e.target.closest?.('[data-voice-go]')) {
            try { localStorage.setItem(introKey, '1'); } catch { /* asked again next time */ }
            $('[data-voice-intro]')?.hidePopover?.();
            switchOn();
        } else if (e.target.closest?.('[data-voice-read]')) {
            read();
        } else if (e.target.closest?.('[data-voice-auto]')) {
            setAuto(!autoOn());
        }
    });

    // Read new steps aloud --------------------------------------------------------
    const autoButton = () => $('[data-voice-auto]');
    const autoOn = () => autoButton()?.getAttribute('aria-pressed') === 'true';
    const showAuto = value => {
        const button = autoButton();
        if (!button) return;
        button.setAttribute('aria-pressed', String(value));
        const label = value ? button.dataset.textOff : button.dataset.textOn;
        button.setAttribute('aria-label', label ?? '');
        button.title = label ?? '';
    };
    const setAuto = value => {
        try { if (value) localStorage.setItem(autoKey, '1'); else localStorage.removeItem(autoKey); } catch { /* this visit only */ }
        showAuto(value);
        const button = autoButton();
        if (value) {
            // The step on screen right away, so the switch answers with what it does.
            pill(button?.dataset.textStarted, 2500);
            read();
        } else {
            window.speechSynthesis?.cancel();
            pill(button?.dataset.textStopped);
        }
    };
    document.addEventListener('dao-cook-step', () => { if (autoOn()) read(); });

    document.addEventListener('visibilitychange', () => {
        if (document.visibilityState === 'visible') listen();
        else { stopListening(); window.speechSynthesis?.cancel(); }
    });

    const showReadButtons = () => {
        const lang = data().lang;
        const can = !!lang && !!localVoice(lang);
        for (const b of $$('[data-voice-read], [data-voice-auto]')) b.hidden = !can;
    };

    const init = () => {
        if (!toggle()) {
            // Left the cooking mode: nothing keeps listening or speaking.
            if (on) setOn(false);
            window.speechSynthesis?.cancel();
            return;
        }
        on = false;
        stopListening();
        showState();
        let auto = false;
        try { auto = localStorage.getItem(autoKey) === '1'; } catch { /* off */ }
        showAuto(auto);
        showReadButtons();
        // Shown wherever the browser could recognise on the device; whether it really can is
        // asked on the first tap (see availability).
        const button = toggle();
        if (button) button.hidden = !Recognition();
    };

    window.speechSynthesis?.addEventListener?.('voiceschanged', () => { if (toggle()) showReadButtons(); });
    window.addEventListener('pageshow', init);
    window.Blazor?.addEventListener('enhancedload', init);

    // For the tests (e2e/tests/cook-voice.spec.ts): the pure parts.
    window.daoVoice = { matchCommand, fold, availability };
})();
