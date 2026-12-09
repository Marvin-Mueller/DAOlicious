// The daily reminder (ADR 0049, Components/Pages/RemindersPage.razor): turns the device's push
// subscription on and off and sends the form (switch, hour, kinds) with it on every change. The
// server renders the state from its cookie; this script only shows which device notice applies
// (iPhone needs the app on the home screen, notifications blocked, push not supported) and
// reveals the today card's "Also as a reminder" link where a reminder can actually arrive.
// Delegated and re-run after enhanced navigation.
(() => {
    'use strict';

    const apple = () => /iPhone|iPad|iPod/.test(navigator.userAgent)
        || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);
    const standalone = () => window.matchMedia?.('(display-mode: standalone)').matches || navigator.standalone === true;
    const supported = () => 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;

    // Which notice the device needs, or null when push works here.
    const deviceState = () => {
        if (!supported()) return apple() && !standalone() ? 'homescreen' : 'unsupported';
        return Notification.permission === 'denied' ? 'blocked' : null;
    };

    const keyBytes = key => {
        const base64 = key.replace(/-/g, '+').replace(/_/g, '/');
        const raw = atob(base64 + '='.repeat((4 - (base64.length % 4)) % 4));
        return Uint8Array.from(raw, c => c.charCodeAt(0));
    };

    const registration = async () => (await navigator.serviceWorker.getRegistration()) ?? navigator.serviceWorker.register('/sw.js');
    const current = async () => (await (await registration())?.pushManager.getSubscription()) ?? null;

    const show = (form, state) => {
        for (const notice of form.querySelectorAll('[data-reminders-device]')) notice.hidden = notice.dataset.remindersDevice !== state;
        const controls = form.querySelector('[data-reminders-controls]');
        if (controls) controls.hidden = state !== null;
    };

    const fail = (form, failed) => {
        const error = form.querySelector('[data-reminders-error]');
        if (error) error.hidden = !failed;
    };

    // Posts the form; with a subscription it carries the device's endpoint and keys.
    const save = async (form, subscription) => {
        const body = new FormData(form);
        if (subscription) {
            const { endpoint, keys } = subscription.toJSON();
            body.append('endpoint', endpoint ?? '');
            body.append('p256dh', keys?.p256dh ?? '');
            body.append('auth', keys?.auth ?? '');
        }
        const res = await fetch(form.action, { method: 'POST', body, credentials: 'same-origin' });
        if (!res.ok) throw new Error(`reminders: ${res.status}`);
        form.dataset.on = subscription ? 'true' : 'false';
    };

    const switchOn = async (form, toggle) => {
        // First call in the tap's handler: iPhone asks only from a user gesture.
        const permission = await Notification.requestPermission();
        if (permission !== 'granted') {
            toggle.checked = false;
            show(form, deviceState());
            return;
        }
        const reg = await registration();
        await navigator.serviceWorker.ready;
        const subscription = (await reg.pushManager.getSubscription())
            ?? await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyBytes(form.dataset.key) });
        await save(form, subscription);
    };

    const switchOff = async form => {
        const subscription = await current();
        await save(form, null);
        await subscription?.unsubscribe().catch(() => { /* the server has forgotten it already */ });
    };

    document.addEventListener('change', async e => {
        const form = e.target.closest?.('[data-reminders]');
        if (!form) return;
        const toggle = form.querySelector('.reminders__on');
        fail(form, false);
        try {
            if (e.target === toggle) await (toggle.checked ? switchOn(form, toggle) : switchOff(form));
            else if (toggle?.checked) await save(form, await current());
        } catch {
            if (e.target === toggle) toggle.checked = !toggle.checked;
            fail(form, true);
        }
    });

    document.addEventListener('submit', e => {
        if (e.target.closest?.('[data-reminders]')) e.preventDefault();
    });

    const setup = async () => {
        for (const link of document.querySelectorAll('[data-reminders-offer][hidden]')) {
            if (deviceState() === null) link.hidden = false;
        }
        const form = document.querySelector('[data-reminders]');
        if (!form) return;
        const state = deviceState();
        show(form, state);
        // On here, but the browser no longer has the subscription (permission taken back, data
        // cleared): say so and let the server forget it.
        if (state === null && form.dataset.on === 'true' && !(await current().catch(() => null))) {
            const toggle = form.querySelector('.reminders__on');
            if (toggle) toggle.checked = false;
            await save(form, null).catch(() => { /* next visit */ });
        }
    };

    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', setup));
    document.addEventListener('DOMContentLoaded', setup);
    if (document.readyState !== 'loading') setup();
})();
