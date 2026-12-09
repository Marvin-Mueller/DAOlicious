// The large timer (cooking mode, docs/features/cooking-mode.md): a ring across the screen with the time in big
// digits, readable from across the kitchen. Opens when a timer starts, when it finishes, or
// when a timer row is tapped; Escape or "Back to the step" closes it. It reads the same
// timers as js/cooking.js (window.daoCook) and only shows them: ringing stays there.
//  - in the last minute the ring turns warm and breathes;
//  - when the time is up the ring closes, a check is drawn and steam rises three times;
//  - other running timers sit below as small rings; tap one to show it large.
(() => {
    const $ = (sel, root = document) => root.querySelector(sel);
    const dialog = () => $('[data-timer-hero]');
    const cook = () => window.daoCook;
    let selected = null;

    const open = id => {
        const d = dialog();
        if (!d || !cook()) return;
        selected = id ?? selected;
        render();
        if (!d.open) {
            try { d.showModal(); } catch { d.setAttribute('open', ''); }
        }
    };

    const close = () => {
        const d = dialog();
        if (d?.open) d.close();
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

    const render = () => {
        const d = dialog();
        if (!d?.open && !d?.hasAttribute('open') || !cook()) return;
        const list = cook().timers();
        const t = list.find(x => x.id === selected) ?? list[0];
        if (!t) { close(); return; }
        selected = t.id;
        const texts = cook().texts();
        const now = Date.now();
        const done = now >= t.end;
        const ending = !done && t.end - now <= 60_000;

        $('[data-hero-arc]', d).style.strokeDashoffset = String(done ? 0 : 100 - cook().share(t, now) * 100);
        d.classList.toggle('is-ending', ending);
        d.classList.toggle('is-done', done);
        const left = $('[data-hero-left]', d);
        const text = done ? texts.textDone ?? '' : cook().format(t.end - now);
        if (left.textContent !== text) left.textContent = text;
        const label = $('[data-hero-label]', d);
        if (label.textContent !== t.label) label.textContent = t.label;
        $('[data-hero-clock]', d).hidden = !t.clock;
        $('[data-hero-plus]', d).hidden = Boolean(t.clock);
        $('[data-hero-off]', d).textContent = done ? texts.textDismiss ?? 'OK' : texts.textCancel ?? '';

        const others = $('[data-hero-others]', d);
        others.replaceChildren(...list.filter(x => x.id !== t.id).map(x => small(x, now)));
        others.hidden = others.children.length === 0;
    };

    document.addEventListener('click', e => {
        const d = dialog();
        if (!d?.contains(e.target)) return;
        if (e.target.closest('[data-hero-close]')) close();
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

    setInterval(render, 1000);
    window.daoTimerHero = { open, close, render };
})();
