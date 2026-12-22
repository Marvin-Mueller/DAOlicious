// Cooking timers as system notifications: tells the device about every change of the timers
// (js/cooking.js), so they ring on any page, in another app and on the lock screen.
// Timers/TimerAlarms.cs is the other end.
(() => {
    let device = null;
    let waiting = null;
    let ringing = new Set(); // ids the system rings for; the page rings for the others itself

    const ask = async (method, ...args) => {
        try {
            ringing = new Set(await device.invokeMethodAsync(method, ...args));
        } catch { ringing = new Set(); }
    };

    // A timer that rang stays on the list until it is dismissed: taking it off stops the sound.
    const send = async timers => {
        if (!device) { waiting = timers; return; }
        await ask('SetAsync', JSON.stringify(timers.map(({ id, label, end, url }) => ({ id, label, end, url }))));
    };

    document.addEventListener('dao-timers-changed', e => { send(e.detail); });

    window.daoTimerAlarms = {
        async connect(alarms) {
            device = alarms;
            if (waiting) await send(waiting);
            else await ask('RingingAsync');
            waiting = null;
        },
        rings: t => ringing.has(t.id),
    };
})();
