// The large timer (cooking mode, docs/features/cooking-mode.md): a ring across the screen with the time in big
// digits, readable from across the kitchen. It reads the same timers as js/cooking.js
// (window.daoCook) and only shows them: ringing stays there. Two modes:
//  - setting (stage 2): a time named in the step, or the clock button in the bar,
//    opens it already set. Dragging around the ring sets whole minutes (one turn is an hour,
//    further turns add hours), the arrow keys do the same; "endet um 12:28" says when it
//    would end. "Timer starten" hands it to cooking.js;
//  - running: opens when a timer starts, when it finishes, or when a timer row is tapped.
//    In the last minute the ring turns warm and breathes; when the time is up the ring
//    closes, a check is drawn and steam rises three times. Other running timers sit below
//    as small rings; tap one to show it large.
// Escape or "Back to the step" closes it. On its own step a running timer then stands in the step
// itself (renderStep): big digits, and the rim of the oven's window as its ring.
(() => {
    const $ = (sel, root = document) => root.querySelector(sel);
    const dialog = () => $('[data-timer-hero]');
    const cook = () => window.daoCook;
    const maxMinutes = 240;
    let selected = null;
    // The timer being set: { seconds, preset, label, stepNo, step, chip }; null while running.
    let draft = null;

    const fill = (template, ...values) => values.reduce((s, v, i) => s.replace(`{${i}}`, v), template ?? '');
    const clockTime = ms => {
        try {
            return new Intl.DateTimeFormat(document.documentElement.lang || undefined, { hour: '2-digit', minute: '2-digit' }).format(new Date(ms));
        } catch {
            return new Date(ms).toTimeString().slice(0, 5);
        }
    };

    const show = () => {
        const d = dialog();
        if (!d.open) {
            try { d.showModal(); } catch { d.setAttribute('open', ''); }
        }
    };

    const open = id => {
        if (!dialog() || !cook()) return;
        draft = null;
        selected = id ?? selected;
        show(); // first: render() leaves a closed view alone
        render();
    };

    // Opens the large timer already set to `seconds` (a chip's time or a default), to adjust and start.
    const set = timer => {
        if (!dialog() || !cook()) return;
        draft = { ...timer, preset: timer.seconds };
        show(); // first: render() leaves a closed view alone
        render();
    };

    const close = () => {
        const d = dialog();
        if (d?.open) d.close();
        else d?.removeAttribute('open');
    };

    const small = (t, now) => {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = 'timer-hero__other';
        b.dataset.heroPick = t.id;
        b.setAttribute('aria-label', t.label);
        const done = now >= t.end;
        b.innerHTML = '<svg viewBox="0 0 36 36" aria-hidden="true"><circle class="timer-hero__track" cx="18" cy="18" r="15"/>'
            + `<circle class="timer-hero__arc" cx="18" cy="18" r="15" pathLength="100" style="stroke-dashoffset:${done ? 0 : 100 - cook().share(t, now) * 100}"/></svg>`;
        const text = document.createElement('span');
        text.textContent = done ? cook().texts().textDone ?? '' : cook().format(t.end - now);
        b.append(text);
        return b;
    };

    const setText = (el, text) => { if (el && el.textContent !== text) el.textContent = text; };

    // The share of the current turn: 12 min -> 0.2; whole hours show a full ring.
    const turnShare = seconds => {
        const minutes = seconds / 60;
        return minutes > 0 && minutes % 60 === 0 ? 1 : (minutes % 60) / 60;
    };

    const placeKnob = (d, share) => {
        const knob = $('[data-hero-knob]', d);
        if (!knob) return;
        // The svg is turned by -90deg, so angle 0 is at the top.
        const a = share * 2 * Math.PI;
        knob.setAttribute('cx', String(60 + 54 * Math.cos(a)));
        knob.setAttribute('cy', String(60 + 54 * Math.sin(a)));
    };

    const draftLabel = () => {
        if (draft.seconds === draft.preset && draft.label) return draft.label;
        const d = dialog();
        const minutes = fill(d.dataset.textMinutes, String(Math.round(draft.seconds / 60)));
        return draft.stepNo ? fill(d.dataset.textLabel, draft.stepNo, minutes) : fill(d.dataset.textOwn, minutes);
    };

    const renderDraft = d => {
        const now = Date.now();
        const share = turnShare(draft.seconds);
        $('[data-hero-arc]', d).style.strokeDashoffset = String(100 - share * 100);
        placeKnob(d, share);
        d.classList.add('is-setting');
        d.classList.remove('is-ending', 'is-done');
        const left = cook().format(draft.seconds * 1000);
        setText($('[data-hero-left]', d), left);
        setText($('[data-hero-ends]', d), fill(d.dataset.textEnds, clockTime(now + draft.seconds * 1000)));
        setText($('[data-hero-label]', d), draftLabel());
        const dial = $('[data-hero-dial]', d);
        dial.setAttribute('role', 'slider');
        dial.setAttribute('aria-label', d.dataset.textDial ?? '');
        dial.tabIndex = 0;
        dial.setAttribute('aria-valuemin', '1');
        dial.setAttribute('aria-valuemax', String(maxMinutes));
        dial.setAttribute('aria-valuenow', String(Math.round(draft.seconds / 60)));
        dial.setAttribute('aria-valuetext', left);
        $('[data-hero-hint]', d).hidden = false;
        $('[data-hero-clock]', d).hidden = true;
        $('[data-hero-start]', d).hidden = false;
        $('[data-hero-close]', d).classList.replace('btn--primary', 'btn--secondary');
        $('[data-hero-plus]', d).hidden = true;
        $('[data-hero-off]', d).hidden = true;
        $('[data-hero-others]', d).hidden = true;
    };

    const render = () => {
        const d = dialog();
        if (!d?.open && !d?.hasAttribute('open') || !cook()) return;
        if (draft) { renderDraft(d); return; }
        const list = cook().timers();
        const t = list.find(x => x.id === selected) ?? list[0];
        if (!t) { close(); return; }
        selected = t.id;
        const texts = cook().texts();
        const now = Date.now();
        const done = now >= t.end;
        const ending = !done && t.end - now <= 60_000;

        $('[data-hero-arc]', d).style.strokeDashoffset = String(done ? 0 : 100 - cook().share(t, now) * 100);
        d.classList.remove('is-setting');
        d.classList.toggle('is-ending', ending);
        d.classList.toggle('is-done', done);
        const dial = $('[data-hero-dial]', d);
        dial.removeAttribute('role');
        dial.removeAttribute('aria-label');
        dial.removeAttribute('tabindex');
        setText($('[data-hero-left]', d), done ? texts.textDone ?? '' : cook().format(t.end - now));
        setText($('[data-hero-ends]', d), done ? '' : fill(d.dataset.textEnds, clockTime(t.end)));
        setText($('[data-hero-label]', d), t.label);
        $('[data-hero-hint]', d).hidden = true;
        $('[data-hero-start]', d).hidden = true;
        $('[data-hero-close]', d).classList.replace('btn--secondary', 'btn--primary');
        $('[data-hero-clock]', d).hidden = !t.clock;
        $('[data-hero-plus]', d).hidden = Boolean(t.clock);
        const off = $('[data-hero-off]', d);
        off.hidden = false;
        setText(off, done ? texts.textDismiss ?? 'OK' : texts.textCancel ?? '');

        const others = $('[data-hero-others]', d);
        others.replaceChildren(...list.filter(x => x.id !== t.id).map(x => small(x, now)));
        others.hidden = others.children.length === 0;
    };

    // On the step ----------------------------------------------------------------------
    // The timers started from a time in this step. Its address and "Schritt 3: " tell them: a time
    // set by hand has another label, and a timer moved here from another device keeps both.
    const timersOf = (step, list) => {
        const no = $('[data-timer]', step)?.dataset.stepNo;
        const start = fill(dialog()?.dataset.textLabel, no, '');
        return list.filter(t => Date.now() < t.end && t.label.startsWith(start)
            && t.url?.split(/[?#]/)[0] === location.pathname && t.url.endsWith(`#${step.id}`));
    };

    // Scrolled away, or behind the bar at the top, the tray or back/next, the digits say nothing: then
    // the timer's tray row stays. The tray is measured as it stands without that row, so the answer
    // does not depend on whether the row shows right now, and the row cannot come and go.
    const inView = (el, step, id) => {
        const box = el.getBoundingClientRect();
        const fixedTop = cover => cover && getComputedStyle(cover).position === 'fixed' ? cover.getBoundingClientRect().top : null;
        const tray = $('[data-cook-timers]');
        const rows = [...tray?.children ?? []].filter(row => !row.hidden);
        const own = rows.find(row => row.dataset.timerId === id)?.getBoundingClientRect();
        const trayTop = rows.some(row => row.dataset.timerId !== id) ? fixedTop(tray) : null;
        const floor = trayTop === null ? fixedTop($('.cook-step__nav', step))
            : trayTop + (own?.height ? own.height + (parseFloat(getComputedStyle(tray).rowGap) || 0) : 0);
        return box.height > 0 && box.top >= ($('.cook__top')?.getBoundingClientRect().bottom ?? 0)
            && box.bottom <= Math.min(floor ?? Infinity, window.innerHeight);
    };

    const renderStep = () => {
        if (!cook() || !$('[data-cook]')) return;
        const current = cook().currentStep();
        const list = cook().timers();
        let here = null;
        for (const box of document.querySelectorAll('[data-step-timer]')) {
            const step = box.closest('[data-step]');
            const t = timersOf(step, list).sort((a, b) => a.end - b.end)[0];
            // Just started: the digits rise. Not on a step that is not shown: the class would wait there
            // and play once the step slides in, which is the step's own motion.
            if (box.hidden && t && step === current) box.classList.add('is-new');
            box.hidden = !t;
            step.classList.toggle('is-timed', Boolean(t));
            if (!t) continue;
            const left = $('[data-timer-open]', box);
            const time = cook().format(t.end - Date.now());
            left.dataset.timerOpen = t.id;
            left.setAttribute('aria-label', `${time}, ${cook().texts().textOpen ?? ''}: ${t.label}`);
            setText(left, time);
            left.classList.toggle('is-long', time.length > 5);
            if (step === current && inView(left, step, t.id)) here = t.id;
            $('[data-step-plus]', box).hidden = Boolean(t.clock);
            step.style.setProperty('--timer-gone', String(100 - cook().share(t, Date.now()) * 100));
        }
        // Its row in the tray would say the same twice.
        for (const row of document.querySelectorAll('[data-timer-id]')) row.classList.toggle('is-on-step', row.dataset.timerId === here);
    };

    // Setting by hand ------------------------------------------------------------------
    const setMinutes = minutes => {
        if (!draft) return;
        draft.seconds = Math.max(1, Math.min(maxMinutes, Math.round(minutes))) * 60;
        render();
    };

    // Dragging: relative to where the finger went down, so touching the ring never changes the
    // time by itself; one full turn is an hour, the value stays within 1 to maxMinutes.
    let drag = null;
    const minuteAt = (dial, e) => {
        const box = dial.getBoundingClientRect();
        const dx = e.clientX - (box.left + box.width / 2);
        const dy = e.clientY - (box.top + box.height / 2);
        const angle = (Math.atan2(dx, -dy) + 2 * Math.PI) % (2 * Math.PI);
        return angle / (2 * Math.PI) * 60;
    };
    const dragTo = (dial, e) => {
        const minute = minuteAt(dial, e);
        // The shorter way round between two pointer events: crossing the top is a small step.
        let delta = minute - drag.last;
        if (delta > 30) delta -= 60;
        else if (delta < -30) delta += 60;
        drag.last = minute;
        drag.minutes = Math.max(1, Math.min(maxMinutes, drag.minutes + delta));
        setMinutes(drag.minutes);
    };

    document.addEventListener('pointerdown', e => {
        const dial = e.target.closest?.('[data-hero-dial]');
        if (!dial || !draft) return;
        e.preventDefault();
        dial.setPointerCapture?.(e.pointerId);
        drag = { minutes: draft.seconds / 60, last: minuteAt(dial, e) };
        dial.classList.add('is-dragging');
    });
    document.addEventListener('pointermove', e => {
        const dial = e.target.closest?.('[data-hero-dial]') ?? (drag && $('[data-hero-dial]'));
        if (drag && dial && draft) dragTo(dial, e);
    });
    const endDrag = () => {
        drag = null;
        $('[data-hero-dial]')?.classList.remove('is-dragging');
    };
    document.addEventListener('pointerup', endDrag);
    document.addEventListener('pointercancel', endDrag);

    document.addEventListener('keydown', e => {
        if (!draft || !e.target.closest?.('[data-hero-dial]')) return;
        const minutes = Math.round(draft.seconds / 60);
        const step = { ArrowUp: 1, ArrowRight: 1, ArrowDown: -1, ArrowLeft: -1, PageUp: 5, PageDown: -5 }[e.key];
        if (step) setMinutes(minutes + step);
        else if (e.key === 'Home') setMinutes(1);
        else if (e.key === 'End') setMinutes(maxMinutes);
        else return;
        e.preventDefault();
    });

    const start = () => {
        if (!draft) return;
        const timer = { ...draft, label: draftLabel() };
        draft = null;
        cook()?.startTimer(timer); // opens the running timer here
    };

    // The clock button in the bar: a timer without a time in the step, 5 minutes to start from.
    const startOwn = () => {
        const step = cook()?.currentStep()?.id ?? '';
        set({ seconds: 300, label: '', stepNo: '', step });
    };

    document.addEventListener('click', e => {
        if (e.target.closest?.('[data-timer-new]')) { startOwn(); return; }
        const more = e.target.closest?.('[data-step-plus]');
        if (more) { cook()?.extendTimer($('[data-timer-open]', more.parentElement).dataset.timerOpen, 60); return; }
        const d = dialog();
        if (!d?.contains(e.target)) return;
        if (e.target.closest('[data-hero-close]')) close();
        else if (e.target.closest('[data-hero-start]')) start();
        else if (e.target.closest('[data-hero-plus]')) { cook()?.extendTimer(selected, 60); render(); }
        else if (e.target.closest('[data-hero-off]')) {
            cook()?.removeTimer(selected);
            selected = null;
            render();
        } else if (e.target.closest('[data-hero-pick]')) {
            selected = e.target.closest('[data-hero-pick]').dataset.heroPick;
            d.classList.remove('is-done'); // the next one's finish plays again
            void d.offsetWidth;
            render();
        }
    });
    // Closed without starting (Escape, "Back to the step"): the draft is dropped.
    document.addEventListener('close', e => { if (e.target === dialog()) draft = null; }, true);

    setInterval(render, 1000);
    window.daoTimerHero = { open, set, close, render, renderStep };
    document.addEventListener('dao-cook-step', renderStep);
    document.addEventListener('animationend', e => e.target.closest?.('[data-step-timer]')?.classList.remove('is-new'));
    window.addEventListener('hashchange', renderStep);
    let scrolled = 0;
    document.addEventListener('scroll', () => { scrolled ||= requestAnimationFrame(() => { scrolled = 0; renderStep(); }); }, { passive: true, capture: true });
    renderStep();
})();
