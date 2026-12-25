// The stills of a walk along the shelves as a strip of small pictures (ScanKeep.razor): what waits for
// a connection, what is being read and what was read is seen on the picture itself, without words.
(() => {
    const strip = () => document.querySelector('[data-keep-film]');

    const elementOf = frame => {
        if (!frame.element) {
            frame.element = strip().parentElement.querySelector('[data-film-frame]').content.firstElementChild.cloneNode(true);
            const picture = frame.element.querySelector('img');
            if (frame.thumb) {
                picture.src = frame.thumb;
                picture.hidden = false;
                frame.element.querySelector(':scope > .icon').remove();
            }
        }
        return frame.element;
    };

    // frames: { thumb, state: 'waiting' | 'sent' | 'read' | 'refused' }, oldest first.
    window.dao.showFilm = (frames, { offline, full }) => {
        const list = strip();
        if (!list) return;
        const next = list.querySelector('[data-film-next]');
        const added = frames.map(elementOf).filter(e => e.parentElement !== list);
        added.forEach(e => list.insertBefore(e, next));
        frames.forEach(f => { f.element.dataset.state = f.state === 'waiting' && offline ? 'offline' : f.state; });
        next.hidden = full;
        // An arc round the shutter: it goes off by itself. A tick in it: that was the last one, on to the check.
        const shutter = document.querySelector('[data-scan-any] [data-scan-shutter]');
        shutter?.setAttribute('data-auto', full ? 'full' : 'on');
        if (full) shutter?.setAttribute('aria-label', list.dataset.check);
        if (added.length) list.scrollTo({ left: list.scrollWidth, behavior: 'smooth' });
    };

    // A still was taken: the picture blinks like a shutter.
    window.dao.filmFlash = picture => {
        if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
        picture?.animate([{ opacity: 0.2 }, { opacity: 1 }], { duration: 280, easing: 'ease-out' });
    };

    // The server says how many photos it has not read yet; it reads them in the order of the walk.
    window.dao.filmRead = (frames, unread) => {
        const sent = frames.filter(f => f.thumb && (f.state === 'sent' || f.state === 'read'));
        sent.slice(0, Math.max(0, sent.length - unread)).forEach(f => { f.state = 'read'; });
    };
})();
