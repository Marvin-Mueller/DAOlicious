// Cooking timers as system notifications: tells the device about every change of the timers
// (js/cooking.js), so they ring on any page, in another app and on the lock screen.
// Timers/TimerAlarms.cs is the other end.
(() => {
    const patience = 1000; // ms; a ring twice is better than none
    let device = null;
    let waiting = null;

    // A timer that rang stays on the list until it is dismissed: taking it off stops the sound.
    const send = async timers => {
        if (!device) { waiting = timers; return; }
        try {
            await device.invokeMethodAsync('SetAsync', JSON.stringify(timers.map(({ id, label, end, url }) => ({ id, label, end, url }))));
        } catch { /* not on the device's list, so the page rings */ }
    };

    document.addEventListener('dao-timers-changed', e => { send(e.detail); });

    window.daoTimerAlarms = {
        async connect(alarms) {
            device = alarms;
            if (waiting) await send(waiting);
            waiting = null;
        },
        // Ids of the timers the system rings for; the page rings for the others itself. Without an
        // answer in time that is all of them.
        async ringing() {
            if (!device) return new Set();
            const late = new Promise(done => { setTimeout(done, patience, []); });
            try {
                return new Set(await Promise.race([device.invokeMethodAsync('RingingAsync'), late]));
            } catch { return new Set(); }
        },
    };
})();
