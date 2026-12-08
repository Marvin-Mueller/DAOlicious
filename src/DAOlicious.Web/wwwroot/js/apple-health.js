// "Add to Apple Health" in the food diary (wish 12h, Diary/AppleHealth.cs): the links open an
// iOS Shortcut, so they only make sense where Apple Health exists. Reveal them on iPhone and
// iPad (iPadOS reports itself as a Mac with touch); everywhere else they stay hidden.
(() => {
    'use strict';

    const apple = () => /iPhone|iPad|iPod/.test(navigator.userAgent)
        || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);

    const reveal = () => {
        // The diary's set-up link lands on the help answer: open it (any device, it is only text).
        if (location.hash === '#health') {
            const answer = document.getElementById('health');
            if (answer instanceof HTMLDetailsElement) answer.open = true;
        }
        if (!apple()) return;
        for (const el of document.querySelectorAll('[data-apple-health][hidden]')) el.hidden = false;
    };

    // Enhanced navigation swaps the page without a load event; Blazor exists only after load.
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', reveal));
    document.addEventListener('DOMContentLoaded', reveal);
    reveal();
})();
