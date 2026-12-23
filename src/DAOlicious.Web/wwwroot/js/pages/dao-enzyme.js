// The DAO enzyme (Components/UI/DaoEnzyme.razor): a drag turns it, a tap makes it swell, and a
// histamine dropped on it (or tapped, or Enter on it) is broken down. It turns slowly by itself
// while it is open, except with reduced motion. Delegated, so it works on every page that has it.
(() => {
    const reach = 80; // px from the middle that count as "on the enzyme"
    const still = () => matchMedia('(prefers-reduced-motion: reduce)').matches;
    const sceneOf = el => el instanceof Element ? el.closest('.dao-enzyme') : null;

    let turn = { rx: -18, ry: 0, vx: 0, vy: 0.35 };
    let drag = null;
    let frame = 0;

    const draw = scene => {
        scene.style.setProperty('--rx', `${turn.rx}deg`);
        scene.style.setProperty('--ry', `${turn.ry}deg`);
    };
    const spin = scene => {
        if (!scene.isConnected || !scene.matches(':popover-open')) { frame = 0; return; }
        if (!drag) {
            const rest = still() ? 0 : 0.35;
            turn.ry += turn.vy;
            turn.rx += turn.vx + (-18 - turn.rx) * 0.02;
            turn.vx *= 0.94;
            turn.vy = turn.vy * 0.97 + rest * 0.03;
        }
        draw(scene);
        frame = requestAnimationFrame(() => spin(scene));
    };

    const place = (ball, x, y) => {
        ball.style.setProperty('--x', `${x}px`);
        ball.style.setProperty('--y', `${y}px`);
    };
    const swell = scene => {
        const mol = scene.querySelector('.dao-enzyme__mol');
        mol.classList.remove('is-fed');
        void mol.offsetWidth;
        mol.classList.add('is-fed');
        if (!still()) turn.vy += 6;
    };
    const say = scene => {
        const balls = [...scene.querySelectorAll('.dao-enzyme__h')];
        const gone = balls.filter(b => b.classList.contains('is-gone')).length;
        const all = gone === balls.length;
        scene.querySelector('.dao-enzyme__text').textContent = gone === 0 ? scene.dataset.textHint
            : all ? scene.dataset.textDone
                : scene.dataset.textCount.replace('{0}', gone).replace('{1}', balls.length);
        scene.querySelector('.dao-enzyme__again').hidden = !all;
    };
    const feed = (scene, ball) => {
        const next = document.activeElement === ball
            ? scene.querySelector('.dao-enzyme__h:not(.is-gone, :focus)') : null;
        ball.classList.add('is-gone');
        swell(scene);
        say(scene);
        next?.focus();
        if (document.activeElement === ball) scene.querySelector('.dao-enzyme__again').focus();
    };
    const reset = scene => {
        scene.querySelectorAll('.dao-enzyme__h').forEach(ball => {
            ball.classList.remove('is-gone', 'is-held');
            place(ball, ball.dataset.x, ball.dataset.y);
        });
        say(scene);
    };

    document.addEventListener('toggle', e => {
        const scene = sceneOf(e.target);
        if (!scene || scene !== e.target) return;
        drag = null;
        cancelAnimationFrame(frame);
        if (e.newState !== 'open') return;
        turn = { rx: -18, ry: 0, vx: 0, vy: still() ? 0 : 0.35 };
        reset(scene);
        spin(scene);
    }, true);

    document.addEventListener('pointerdown', e => {
        const scene = sceneOf(e.target);
        if (!scene || drag || e.target.closest('.dao-enzyme__close, .dao-enzyme__again')) return;
        const box = scene.querySelector('.dao-enzyme__scene').getBoundingClientRect();
        const ball = e.target.closest('.dao-enzyme__h');
        drag = { id: e.pointerId, scene, ball, x: e.clientX, y: e.clientY, moved: 0, midX: box.left + box.width / 2, midY: box.top + box.height / 2 };
        ball?.classList.add('is-held');
        ball?.setPointerCapture(e.pointerId);
    });
    document.addEventListener('pointermove', e => {
        if (!drag || e.pointerId !== drag.id) return;
        const dx = e.clientX - drag.x;
        const dy = e.clientY - drag.y;
        drag.x = e.clientX;
        drag.y = e.clientY;
        drag.moved += Math.abs(dx) + Math.abs(dy);
        if (drag.ball) {
            const [x, y] = [e.clientX - drag.midX, e.clientY - drag.midY];
            if (drag.moved > 8) place(drag.ball, x, y);
            drag.scene.querySelector('.dao-enzyme__mol').classList.toggle('is-hungry', Math.hypot(x, y) < reach);
        } else {
            turn.ry += dx * 0.6;
            turn.rx = Math.max(-70, Math.min(70, turn.rx - dy * 0.6));
            turn.vy = still() ? 0 : dx * 0.6;
            turn.vx = still() ? 0 : -dy * 0.3;
        }
    });
    let dragged = false; // the click after a drag is not a tap
    const release = e => {
        if (!drag || e.pointerId !== drag.id) return;
        const { scene, ball, moved, midX, midY } = drag;
        drag = null;
        dragged = moved > 8;
        scene.querySelector('.dao-enzyme__mol').classList.remove('is-hungry');
        if (!ball) {
            if (!dragged && e.type === 'pointerup' && e.target.closest('.dao-enzyme__scene')) swell(scene);
            return;
        }
        ball.classList.remove('is-held');
        if (!dragged) return; // a tap: the click below
        if (e.type === 'pointerup' && Math.hypot(e.clientX - midX, e.clientY - midY) < reach) feed(scene, ball);
        else place(ball, ball.dataset.x, ball.dataset.y);
    };
    document.addEventListener('pointerup', release);
    document.addEventListener('pointercancel', release);
    document.addEventListener('click', e => {
        const scene = sceneOf(e.target);
        if (!scene) return;
        const ball = e.target.closest('.dao-enzyme__h');
        // detail 0: the keyboard, which has no drag before it.
        if (ball && (e.detail === 0 || !dragged)) feed(scene, ball);
        if (e.target.closest('.dao-enzyme__again')) { reset(scene); scene.querySelector('.dao-enzyme__h').focus(); }
    });

    // Seven taps on the version at the bottom of help.
    let taps = 0;
    let lastTap = 0;
    document.addEventListener('click', e => {
        if (!(e.target instanceof Element) || !e.target.closest('[data-dao-taps]')) return;
        taps = e.timeStamp - lastTap < 1500 ? taps + 1 : 1;
        lastTap = e.timeStamp;
        if (taps < 7) return;
        taps = 0;
        document.querySelector('.dao-enzyme')?.showPopover();
    });
})();
