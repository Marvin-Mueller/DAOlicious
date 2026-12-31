// Tells a script whether a change on the page answers a form the person sent here, so that only
// their own change moves (js/count-roll.js, js/list-motion.js): never a load, a link, or what
// someone else changed. Loaded before both.
(() => {
    const answerMs = 10000; // as long as js/instant.js waits for an answer
    window.daoAfterPost = beforePost => {
        let posted = -Infinity;
        const forget = () => { posted = -Infinity; };
        // Window, capture phase, loaded before js/instant.js: the page still shows the old state here.
        window.addEventListener('submit', e => {
            if (!(e.target instanceof HTMLFormElement) || e.target.method !== 'post') return;
            posted = performance.now();
            beforePost();
        }, true);
        document.addEventListener('click', e => { if (e.target instanceof Element && e.target.closest('a[href]')) forget(); }, true);
        window.addEventListener('popstate', forget);
        return { answering: () => performance.now() - posted <= answerMs, forget };
    };
})();
