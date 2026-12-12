// Settings → Berechtigungen (Components/UI/SettingsPermissionsSheet.razor): shows whether this
// device lets DAOlicious send notifications and use the camera. Reads the Permissions API where
// the browser has it and Notification.permission for notifications (the more reliable source
// there); a browser that cannot tell keeps "Unbekannt". Never asks for a permission itself.
// Re-run after enhanced navigation.
(() => {
    'use strict';

    const states = { default: 'prompt', prompt: 'prompt', granted: 'granted', denied: 'denied' };

    const show = (item, state) => {
        for (const label of item.querySelectorAll('[data-state]')) label.hidden = label.dataset.state !== state;
        item.dataset.permissionState = state;
    };

    const query = async name => {
        try {
            return (await navigator.permissions?.query({ name })) ?? null;
        } catch {
            return null; // this browser does not know the name (e.g. camera in Firefox)
        }
    };

    const watch = async item => {
        const name = item.dataset.permission;
        const status = await query(name);
        const read = () => name === 'notifications' && 'Notification' in window
            ? states[Notification.permission] ?? 'unknown'
            : states[status?.state] ?? 'unknown';
        show(item, read());
        if (status) status.onchange = () => show(item, read());
    };

    const init = () => document.querySelectorAll('[data-permission]').forEach(watch);
    init();
    window.Blazor?.addEventListener('enhancedload', init);
})();
