// Cooking timers as system notifications: tells the device about every change of the timers
// (js/cooking.js), so they ring on another page, in another app and on the lock screen.
// Timers/TimerAlarms.cs is the other end.
(() => {
    let device = null;
    let waiting = null;
    let on = false; // the person allowed notifications

    const send = async timers => {
        if (!device) { waiting = timers; return; }
        const running = timers.filter(t => !t.rung).map(({ id, label, end, url }) => ({ id, label, end, url }));
        try {
            on = await device.invokeMethodAsync('SetAsync', JSON.stringify(running));
        } catch { on = false; /* the page still rings while it is on screen */ }
    };

    document.addEventListener('dao-timers-changed', e => { send(e.detail); });

    window.daoTimerAlarms = {
        async connect(alarms) {
            device = alarms;
            if (waiting) await send(waiting);
            else on = await device.invokeMethodAsync('MayRingAsync');
            waiting = null;
        },
        // It ended while no page could ring, so the system did: coming back must not ring again.
        rang: t => on && Date.now() - t.end > 3000,
    };
})();
