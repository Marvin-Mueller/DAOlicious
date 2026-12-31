// Cooking mode (/recipe/<id>/cook, docs/features/cooking-mode.md) on top of the static page:
//  - one step per screen: back/next anchors, swipe (touch or trackpad), arrow keys; the step sits in the URL hash;
//  - durations in a step open the large timer already set (js/timer-hero.js); timers live in localStorage (they survive a reload),
//    ring with sound, vibration and a notification (when allowed) and show on top;
//  - the screen stays on (Screen Wake Lock) while the page is open and visible;
//  - ingredients can be ticked off on the first screen and in every step (sessionStorage,
//    per recipe, shared with the recipe page: js/recipe-checks.js);
//  - on an iPhone a timer can go to the Clock app through a one-time Shortcut
//    (/guide/timer), so it runs on the lock screen; a web app cannot show one there.
// Without it the page is a long list of steps. In the web app timers ring on any page. In the
// native app the system rings for them; where it may not, the page on screen that shows them does.
(() => {
    const timersKey = 'dao-cook-timers';
    const $ = (sel, root = document) => root.querySelector(sel);
    const $$ = (sel, root = document) => [...root.querySelectorAll(sel)];
    const root = () => $('[data-cook]');

    // Steps ---------------------------------------------------------------------------
    const steps = () => $$('[data-step]', root() ?? document);
    let current = 0;

    const show = (index, push = true) => {
        const all = steps();
        if (!all.length) return;
        const next = Math.max(0, Math.min(index, all.length - 1));
        // The new step slides in from the side it came from (css/cooking.css); only after a tap,
        // swipe or key, never when the page opens.
        const dir = push && next !== current ? (next > current ? 'next' : 'prev') : '';
        current = next;
        all.forEach((step, i) => {
            step.classList.toggle('is-current', i === current);
            step.classList.remove('is-entering');
        });
        if (dir) {
            root().dataset.dir = dir;
            void all[current].offsetWidth; // restart the animation when the same step comes back
            all[current].classList.add('is-entering');
        }
        const bar = $('[data-cook-bar]');
        if (bar) {
            bar.toggleAttribute('data-turned', dir !== ''); // the line only moves with a turn (css/cooking.css)
            // Segments up to the current screen; two people share one line (js/cook-together.js).
            bar.style.width = `${(window.daoCookTogether?.share() ?? (current + 1) / all.length) * 100}%`;
        }
        const hash = `#schritt-${current}`;
        // replaceState: "back" leaves the cooking mode instead of walking through every step.
        if (push && location.hash !== hash) history.replaceState(history.state, '', location.pathname + location.search + hash);
        window.scrollTo({ top: 0 });
        // A step the person moved to (not the one the page opened on): js/cook-voice.js may read it aloud.
        if (dir) document.dispatchEvent(new CustomEvent('dao-cook-step'));
    };

    // One screen on or back. While two people cook together, js/cook-together.js knows which is this person's next.
    const turn = delta => { if (!window.daoCookTogether?.turn(delta)) show(current + delta); };

    const fromHash = () => {
        const n = Number.parseInt((location.hash.match(/^#schritt-(\d+)$/) ?? [])[1] ?? '0', 10);
        return Number.isNaN(n) ? 0 : n;
    };

    // Swipe: a mostly horizontal move of at least 50px pages; vertical scrolling stays.
    // The last position comes from touchmove, and touchcancel counts like touchend: iOS Safari
    // may end a gesture with touchcancel (once it starts its own panning or bounce) and then
    // reports no changedTouches position worth reading, so the swipe used to get lost there.
    let touch = null;
    const onTouchStart = e => {
        touch = e.touches.length === 1
            ? { x: e.touches[0].clientX, y: e.touches[0].clientY, lx: e.touches[0].clientX, ly: e.touches[0].clientY }
            : null;
    };
    const onTouchMove = e => {
        if (!touch) return;
        if (e.touches.length !== 1) { touch = null; return; }
        touch.lx = e.touches[0].clientX;
        touch.ly = e.touches[0].clientY;
    };
    const onTouchEnd = e => {
        if (!touch) return;
        const end = e.changedTouches?.[0];
        const dx = (e.type === 'touchend' && end ? end.clientX : touch.lx) - touch.x;
        const dy = (e.type === 'touchend' && end ? end.clientY : touch.ly) - touch.y;
        touch = null;
        if (Math.abs(dx) < 50 || Math.abs(dx) < Math.abs(dy) * 1.2) return;
        turn(dx < 0 ? 1 : -1);
    };

    // Trackpad (two fingers sideways on a Mac or laptop): the same as a swipe. The deltas of
    // one gesture add up; after a page turn the rest of the gesture (its momentum) is ignored
    // until the wheel has been quiet for a moment.
    let wheelSum = 0, wheelLocked = false, wheelQuiet = 0;
    const onWheel = e => {
        if (Math.abs(e.deltaX) <= Math.abs(e.deltaY)) return;
        e.preventDefault(); // no browser history swipe while cooking
        clearTimeout(wheelQuiet);
        wheelQuiet = setTimeout(() => { wheelSum = 0; wheelLocked = false; }, 250);
        if (wheelLocked) return;
        wheelSum += e.deltaX;
        if (Math.abs(wheelSum) < 80) return;
        wheelLocked = true;
        turn(wheelSum > 0 ? 1 : -1);
    };

    const onKey = e => {
        if (!root() || e.altKey || e.ctrlKey || e.metaKey || e.target.closest?.('input, textarea, select, dialog')) return;
        if (e.key === 'ArrowRight') turn(1);
        else if (e.key === 'ArrowLeft') turn(-1);
    };

    // Ingredients ticked off ------------------------------------------------------------
    const checksKey = () => `dao-cook-checks:${root()?.dataset.cook ?? ''}`;
    const readChecks = () => { try { return JSON.parse(sessionStorage.getItem(checksKey()) ?? '[]'); } catch { return []; } };
    // restored: put back as the page opens, so without the motion of a tap (css/character.css).
    const applyChecks = (restored = false) => {
        const done = new Set(readChecks());
        for (const button of $$('[data-cook-check]')) {
            const on = done.has(button.dataset.cookCheck);
            if (on !== button.classList.contains('shop-item--done')) button.classList.toggle('shop-item--restored', restored);
            button.classList.toggle('shop-item--done', on);
            button.setAttribute('aria-pressed', String(on));
        }
    };
    const toggleCheck = button => {
        const done = new Set(readChecks());
        const key = button.dataset.cookCheck;
        if (!done.delete(key)) done.add(key);
        try { sessionStorage.setItem(checksKey(), JSON.stringify([...done])); } catch { /* blocked: on screen only */ }
        applyChecks();
        document.dispatchEvent(new CustomEvent('dao-checks-changed')); // shows "Untick all" (recipe-checks.js)
    };
    // "Untick all" (recipe-checks.js) cleared the storage.
    document.addEventListener('dao-checks-changed', () => { if (root()) applyChecks(); });

    // Timers ----------------------------------------------------------------------------
    // A finished timer stays until dismissed, at most an hour.
    let memory = [];
    const timers = () => {
        try {
            const list = JSON.parse(localStorage.getItem(timersKey) ?? '[]');
            return Array.isArray(list) ? list.filter(t => Date.now() - t.end < 3600_000) : [];
        } catch {
            return memory; // storage blocked: timers live on this page only
        }
    };
    const writeTimers = list => {
        memory = list;
        try {
            if (list.length) localStorage.setItem(timersKey, JSON.stringify(list));
            else localStorage.removeItem(timersKey);
        } catch { /* see timers() */ }
        document.dispatchEvent(new CustomEvent('dao-timers-changed', { detail: list })); // the native app rings for them
    };

    // The recipe page has no cooking root, only its timer pill, which carries the same texts.
    const texts = () => (root() ?? $('[data-cook-timers]'))?.dataset ?? {};

    // Clock app (iPhone): a Shortcut named like this starts a timer with the seconds it gets.
    const clockKey = 'dao-clock-timer';
    const clockShortcut = 'DAOlicious Timer'; // TimerGuide.ShortcutName
    const isApple = () => /iPhone|iPad|iPod/.test(navigator.userAgent)
        || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    const clockOn = () => { try { return isApple() && localStorage.getItem(clockKey) === '1'; } catch { return false; } };
    // iOS always shows the Shortcuts app while a shortcut runs. In Safari, x-callback-url brings
    // the person straight back to this page. An app on the home screen cannot be targeted by a
    // URL (it would open in Safari instead), so there iOS's own "< DAOlicious" link leads back.
    const toClock = seconds => {
        const run = `name=${encodeURIComponent(clockShortcut)}&input=text&text=${Math.round(seconds)}`;
        const installed = matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;
        if (installed) {
            location.href = `shortcuts://run-shortcut?${run}`;
            return;
        }
        const back = encodeURIComponent(location.href);
        location.href = `shortcuts://x-callback-url/run-shortcut?${run}&x-success=${back}&x-cancel=${back}&x-error=${back}`;
    };
    // Rows that were just started rise into the tray; rows restored after a reload do not.
    const fresh = new Set();
    let baseTitle = '';

    // Sound may only start after a tap: the context is created or woken on every tap on the
    // cooking page, so timers that survived a reload ring as well.
    let audio = null;
    const wakeAudio = () => {
        try {
            audio ??= new (window.AudioContext || window.webkitAudioContext)();
            if (audio.state === 'suspended') audio.resume().catch(() => {});
        } catch { audio = null; }
    };

    // Starts a timer of `seconds` with `label`; `step` is the screen that started it. A chip in the
    // step text bounces. Called by the large timer once it is set (js/timer-hero.js) and by voice.
    const startTimer = ({ seconds, label, step = '', chip = null }) => {
        if (!(seconds > 0)) return;
        wakeAudio();
        if ('Notification' in window && Notification.permission === 'default') Notification.requestPermission().catch(() => {});
        const list = timers();
        // url: the step that started it, for the notification (sw.js). clock: the Clock app
        // rings for it, so this page only shows it.
        const clock = clockOn();
        const now = Date.now();
        const id = `${now}`;
        list.push({
            id, label, start: now, end: now + seconds * 1000,
            rung: false, clock, url: location.pathname + location.search + (step ? `#${step}` : ''),
        });
        fresh.add(id);
        writeTimers(list);
        render();
        if (chip) {
            chip.classList.remove('timer-chip--started');
            void chip.offsetWidth;
            chip.classList.add('timer-chip--started');
        }
        window.daoTimerHero?.open(id);
        if (clock) toClock(seconds);
    };
    // What a chip in the step text stands for: its time, label and screen.
    const chipTimer = chip => ({
        seconds: Number(chip.dataset.timer), label: chip.dataset.label ?? chip.textContent.trim(),
        stepNo: chip.dataset.stepNo ?? '', step: chip.closest('[data-step]')?.id ?? '', chip,
    });

    // +1 minute from the large view; a timer in the Clock app cannot be changed from here.
    const extendTimer = (id, seconds) => {
        const list = timers();
        const t = list.find(x => x.id === id);
        if (!t || t.clock) return;
        const now = Date.now();
        if (now >= t.end) { t.start = now; t.end = now; t.rung = false; }
        t.end += seconds * 1000;
        writeTimers(list);
        render();
    };

    // The recipe's timers moved to or from another device (js/cook-move.js).
    const replaceTimers = (out, into) => {
        const ids = new Set([...out, ...into].map(t => t.id));
        into.forEach(t => fresh.add(t.id));
        writeTimers([...timers().filter(t => !ids.has(t.id)), ...into]);
        render();
        window.daoTimerHero?.render();
    };

    const removeTimer = id => { writeTimers(timers().filter(t => t.id !== id)); render(); };

    const format = ms => {
        const s = Math.max(0, Math.ceil(ms / 1000));
        const h = Math.floor(s / 3600);
        const m = Math.floor((s % 3600) / 60);
        const pad = n => String(n).padStart(2, '0');
        return h ? `${h}:${pad(m)}:${pad(s % 60)}` : `${m}:${pad(s % 60)}`;
    };

    // One row per timer, built once; each second only the time left changes. The button is
    // only replaced when the timer finishes (cancel -> OK), so a tap is never lost.
    // The ring empties with the time left (stroke-dashoffset over pathLength 100, eased over
    // one second per tick); when it is done, a check is drawn in its place.
    const ring = () => {
        const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
        svg.setAttribute('class', 'cook-timer__ring');
        svg.setAttribute('viewBox', '0 0 36 36');
        svg.setAttribute('aria-hidden', 'true');
        svg.innerHTML = '<circle class="cook-timer__track" cx="18" cy="18" r="15"/>'
            + '<circle class="cook-timer__arc" cx="18" cy="18" r="15" pathLength="100"/>'
            + '<path class="cook-timer__tick" d="m12 18.5 4 4 8-9" pathLength="100"/>';
        return svg;
    };

    const row = t => {
        const el = document.createElement('div');
        el.className = 'cook-timer';
        el.dataset.timerId = t.id;
        if (fresh.delete(t.id)) el.classList.add('cook-timer--new');
        const label = document.createElement('span');
        label.className = 'cook-timer__label';
        label.textContent = t.label;
        if (t.clock && texts().textClock) {
            const where = document.createElement('span');
            where.className = 'cook-timer__where';
            where.textContent = texts().textClock;
            label.append(where);
        }
        const left = document.createElement('span');
        left.className = 'cook-timer__left';
        // Tapping the timer opens it large (js/timer-hero.js).
        const open = document.createElement('button');
        open.type = 'button';
        open.className = 'cook-timer__open';
        open.dataset.timerOpen = t.id;
        open.setAttribute('aria-label', `${texts().textOpen ?? ''}: ${t.label}`);
        open.append(ring(), label, left);
        el.append(open);
        return el;
    };

    const share = (t, now) => {
        const total = t.end - (t.start ?? Number(t.id));
        return total > 0 ? Math.max(0, Math.min(1, (t.end - now) / total)) : 0;
    };

    const button = (t, done) => {
        const b = document.createElement('button');
        b.type = 'button';
        b.dataset.cookTimerOff = t.id;
        if (done) {
            b.className = 'btn btn--sm';
            b.textContent = texts().textDismiss ?? 'OK';
            return b;
        }
        b.className = 'icon-btn';
        b.setAttribute('aria-label', texts().textCancel ?? '');
        b.title = texts().textCancel ?? '';
        // Blazor in the native app builds the template node by node, so its icon is a plain child there.
        const template = root()?.querySelector('template[data-icon="x"]');
        const icon = template?.content.firstElementChild ?? template?.firstElementChild;
        if (icon) b.append(icon.cloneNode(true));
        return b;
    };

    const render = () => {
        const box = $('[data-cook-timers]');
        if (!box) return;
        const list = timers();
        box.hidden = list.length === 0;
        const now = Date.now();
        const rows = new Map([...box.children].filter(el => el.dataset.timerId).map(el => [el.dataset.timerId, el]));
        list.forEach((t, i) => {
            const done = now >= t.end;
            const el = rows.get(t.id) ?? row(t);
            rows.delete(t.id);
            if (box.children[i] !== el) box.insertBefore(el, box.children[i] ?? null);
            el.querySelector('.cook-timer__arc')?.style.setProperty('stroke-dashoffset', String(100 - share(t, now) * 100));
            const left = el.querySelector('.cook-timer__left');
            const text = done ? texts().textDone ?? '' : format(t.end - now);
            if (left.textContent !== text) left.textContent = text;
            el.classList.toggle('cook-timer--ending', !done && t.end - now <= 60_000);
            if (el.dataset.done !== String(done) || !el.querySelector('[data-cook-timer-off]')) {
                el.dataset.done = String(done);
                el.classList.toggle('cook-timer--done', done);
                el.querySelector('[data-cook-timer-off]')?.remove();
                el.append(button(t, done));
            }
        });
        rows.forEach(el => el.remove());
        window.daoTimerHero?.renderStep();

        // A chip whose timer is running says so; the hint to the Clock app only on an iPhone
        // that has not set it up yet.
        const running = new Set(list.filter(t => now < t.end).map(t => t.label));
        for (const chip of $$('[data-timer]')) chip.classList.toggle('is-running', running.has(chip.dataset.label));
        const hint = $('[data-cook-clock]', box);
        if (hint) hint.hidden = !isApple() || clockOn();

        // The tab shows the next timer, so it is visible from another tab or window.
        if (baseTitle) {
            const next = list.filter(t => now < t.end).sort((a, b) => a.end - b.end)[0];
            const anyDone = list.some(t => now >= t.end);
            const title = next ? `${format(next.end - now)} · ${baseTitle}` : anyDone ? `${texts().textDone ?? ''} · ${baseTitle}` : baseTitle;
            if (document.title !== title) document.title = title;
        }
    };

    const announce = text => {
        const live = $('[data-cook-announce]');
        if (live) live.textContent = text;
    };

    // Three rising notes that ring out into each other (prototype), as loud as a kitchen needs.
    const chime = () => {
        if (!audio) return;
        try {
            if (audio.state === 'suspended') audio.resume().catch(() => {});
            const at = audio.currentTime + 0.05;
            [660, 880, 990].forEach((note, i) => {
                const start = at + i * 0.18;
                const osc = audio.createOscillator();
                const gain = audio.createGain();
                osc.frequency.value = note;
                gain.gain.setValueAtTime(0.0001, start);
                gain.gain.exponentialRampToValueAtTime(0.4, start + 0.02);
                gain.gain.exponentialRampToValueAtTime(0.001, start + 0.9);
                osc.connect(gain).connect(audio.destination);
                osc.start(start);
                osc.stop(start + 1);
            });
        } catch { /* no sound: vibration and the screen still show it */ }
    };

    const notify = async t => {
        if (!('Notification' in window) || Notification.permission !== 'granted') return;
        const title = texts().textNotify || t.label;
        const options = { body: t.label, tag: 'dao-cook-timer', renotify: true, icon: '/icons/icon-192.png', data: { url: t.url ?? '/' } };
        try {
            // Android only shows notifications through the service worker.
            const reg = await navigator.serviceWorker?.getRegistration();
            if (reg) await reg.showNotification(title, options);
            else new Notification(title, options);
        } catch { /* not allowed here: sound and screen are enough */ }
    };

    // Shows a finished timer large and tells screen readers, once per page. It needs no sound, so
    // it never waits for one.
    const shown = new Set();
    const showFinish = t => {
        const finish = `${t.id}/${t.end}`; // a minute more makes it a new finish
        if (shown.has(finish)) return;
        shown.add(finish);
        window.daoTimerHero?.open(t.id);
        announce(`${texts().textNotify ?? ''}: ${t.label}`);
    };

    // Rings each finished timer once (a chime, again after 5 and 10 seconds).
    const ringOut = t => {
        chime();
        setTimeout(chime, 5000);
        setTimeout(chime, 10000);
        navigator.vibrate?.([400, 200, 400, 200, 400]);
        notify(t);
    };

    // The native app has a web view per page over the same timers, and each needs a touch of its
    // own before it can make a sound. A page that is hidden or still silent must not use up the
    // only ring: a silent one shows the finished timer and rings from its first touch or key on. A
    // browser tab always may ring, and so may a timer that the Clock app sounds.
    const inApp = document.documentElement.hasAttribute('data-app');
    const watching = () => !inApp || (document.visibilityState === 'visible' && $('[data-cook-timers]') !== null);
    const mayRing = () => {
        if (!inApp) return true;
        if (audio && audio.state !== 'running') audio.resume().catch(() => {}); // after a call or another app's sound
        return audio?.state === 'running';
    };

    // Rings what is over, except for the timers whose ids are in `elsewhere`. Reads the list and
    // the screen anew: both may have changed while the device was asked.
    const ringDue = elsewhere => {
        if (!watching()) return;
        const list = timers();
        let changed = false;
        for (const t of list) {
            if (t.rung || Date.now() < t.end) continue;
            const quiet = t.clock || elsewhere.has(t.id); // the Clock app rings, or the native app's notification
            showFinish(t); // also where it may not sound yet
            if (!quiet && !mayRing()) continue;
            t.rung = true;
            changed = true;
            if (!quiet) ringOut(t);
        }
        if (changed) writeTimers(list);
        render();
    };

    // The device is asked anew for every finished timer: it may have been started in another web
    // view, and notifications can be switched off at any time.
    let asking = false;
    const askDevice = async alarms => {
        if (asking) return;
        asking = true;
        try { ringDue(await alarms.ringing()); } finally { asking = false; }
    };

    const tick = () => {
        if (!watching()) return;
        const list = timers();
        if (!list.length) return;
        const due = list.filter(t => !t.rung && Date.now() >= t.end);
        // The web app first asks whether the timer went along to another device (js/cook-move.js).
        const alarms = window.daoTimerAlarms ?? window.daoCookMove;
        if (alarms !== window.daoCookMove) due.forEach(showFinish);
        if (!due.length) render();
        else if (alarms) { render(); askDevice(alarms); }
        else ringDue(new Set());
    };
    setInterval(tick, 1000);

    // Voice commands (js/cook-voice.js, docs/features/voice-in-cooking-mode.md) do what the buttons do.
    const go = delta => { window.daoTimerHero?.close(); turn(delta); };
    const currentStep = () => steps()[current] ?? null;
    // The step's first timer that is not running yet; false when the step names no time.
    const startStepTimer = () => {
        const step = currentStep();
        const chips = step ? $$('[data-timer]', step) : [];
        if (!chips.length) return false;
        const idle = chips.find(c => !c.classList.contains('is-running'));
        if (idle) startTimer(chipTimer(idle));
        return true;
    };
    const nextRunning = () => timers().filter(t => Date.now() < t.end).sort((a, b) => a.end - b.end)[0] ?? null;
    const stopTimer = () => {
        const t = nextRunning();
        if (!t) return false;
        removeTimer(t.id);
        window.daoTimerHero?.render();
        return true;
    };
    const plusMinute = () => {
        const t = nextRunning();
        if (!t || t.clock) return false;
        extendTimer(t.id, 60);
        return true;
    };

    // For the large view (js/timer-hero.js) and voice: same timers, same storage.
    window.daoCook = { show, current: () => current, timers, startTimer, removeTimer, replaceTimers, extendTimer, format, share, texts, go, currentStep, startStepTimer, stopTimer, plusMinute };

    // Screen stays on -------------------------------------------------------------------
    let lock = null;
    // No indicator on purpose: keeping the screen on is simply what cooking mode does.
    const keepAwake = async () => {
        if (!root() || !('wakeLock' in navigator) || document.visibilityState !== 'visible') return;
        if (lock && !lock.released) return;
        try {
            lock = await navigator.wakeLock.request('screen');
        } catch { /* not allowed (low battery, iOS settings): the screen may sleep as usual */ }
    };
    const letSleep = () => { lock?.release().catch(() => {}); lock = null; };

    // Wiring ----------------------------------------------------------------------------
    document.addEventListener('click', e => {
        if (!root()) { onPageTimer(e); return; }
        const go = e.target.closest?.('[data-cook-go]');
        const chip = e.target.closest?.('[data-timer]');
        const check = e.target.closest?.('[data-cook-check]');
        const off = e.target.closest?.('[data-cook-timer-off]');
        const big = e.target.closest?.('[data-timer-open]');
        if (!go && !chip && !check && !off && !big) return;
        // Before Blazor's enhanced navigation sees the anchor.
        e.preventDefault();
        e.stopPropagation();
        if (go) turn(Number(go.dataset.cookGo) - current);
        // A named time opens the large timer already set; without it, it starts right away.
        else if (chip) (window.daoTimerHero?.set ?? startTimer)(chipTimer(chip));
        else if (check) toggleCheck(check);
        else if (off) removeTimer(off.dataset.cookTimerOff);
        else window.daoTimerHero?.open(big.dataset.timerOpen);
    }, true);
    // The recipe page (no cooking root): a time in a step starts its timer at once, and a tap
    // on the pill ends it, done or not.
    const onPageTimer = e => {
        if (!$('[data-cook-timers]')) return;
        const chip = e.target.closest?.('[data-timer]');
        const pill = e.target.closest?.('[data-timer-open], [data-cook-timer-off]');
        if (!chip && !pill) return;
        e.preventDefault();
        e.stopPropagation();
        if (chip) { if (!chip.classList.contains('is-running')) startTimer(chipTimer(chip)); }
        else removeTimer(pill.dataset.timerOpen ?? pill.dataset.cookTimerOff);
    };
    document.addEventListener('keydown', onKey);
    // A finger's pointerdown does not count as a user activation by the HTML standard, its pointerup
    // and click do; keys page through the steps too. Capture: the click handler above stops the event.
    for (const type of ['pointerdown', 'pointerup', 'click', 'keydown']) {
        document.addEventListener(type, () => { if (root() || $('[data-cook-timers], [data-cook-take]')) wakeAudio(); }, { capture: true, passive: true });
    }
    // Anywhere on the cooking page, not only on the step's text: a short step leaves most of the
    // screen empty, and a swipe there must turn the step too. Not on the top bar (pulled down to
    // close), in sheets or dialogs, or on a range or text input.
    document.addEventListener('touchstart', e => {
        if (root() && !e.target.closest?.('.cook__top, dialog, [popover], input, textarea, select')) onTouchStart(e);
    }, { passive: true });
    document.addEventListener('touchmove', onTouchMove, { passive: true });
    document.addEventListener('touchend', e => { if (touch) onTouchEnd(e); }, { passive: true });
    document.addEventListener('touchcancel', e => { if (touch) onTouchEnd(e); }, { passive: true });
    document.addEventListener('wheel', e => { if (root() && !e.target.closest?.('dialog, [popover]')) onWheel(e); }, { passive: false });
    document.addEventListener('visibilitychange', () => { if (document.visibilityState === 'visible') { keepAwake(); tick(); render(); } });

    // Guide /guide/timer: the switch for the Clock app and a 10-second test.
    const initClockGuide = () => {
        const toggle = $('[data-clock-switch]');
        if (!toggle) return;
        try { toggle.checked = localStorage.getItem(clockKey) === '1'; } catch { /* stays off */ }
    };
    document.addEventListener('change', e => {
        if (!e.target.matches?.('[data-clock-switch]')) return;
        try {
            if (e.target.checked) localStorage.setItem(clockKey, '1');
            else localStorage.removeItem(clockKey);
        } catch { /* storage blocked: the switch cannot be kept */ }
    });
    document.addEventListener('click', e => {
        if (e.target.closest?.('[data-clock-test]')) toClock(10);
    });

    const init = () => {
        initClockGuide();
        const cook = root();
        if (!cook) { letSleep(); baseTitle = ''; render(); return; }
        baseTitle = cook.dataset.pageTitle || document.title; // from the server: never already prefixed
        show(fromHash(), false);
        applyChecks(true);
        render();
        keepAwake();
    };

    window.addEventListener('hashchange', () => { if (root()) show(fromHash(), false); });
    window.addEventListener('pageshow', init);
    window.Blazor?.addEventListener('enhancedload', init);
    window.daoCook.start = init; // the native app renders the page after this script ran
    init();
})();
