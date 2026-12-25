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

    // frames: { thumb, state: 'waiting' | 'sent' | 'read' }, oldest first.
    window.dao.showFilm = (frames, { offline, full }) => {
        const list = strip();
        if (!list) return;
        const next = list.querySelector('[data-film-next]');
        const added = frames.map(elementOf).filter(e => e.parentElement !== list);
        added.forEach(e => list.insertBefore(e, next));
        frames.forEach(f => { f.element.dataset.state = f.state === 'waiting' && offline ? 'offline' : f.state; });
        next.hidden = full;
        if (added.length) list.scrollTo({ left: list.scrollWidth, behavior: 'smooth' });
    };

    // The server says how many photos it has not read yet; it reads them in the order of the walk.
    window.dao.filmRead = (frames, unread) => {
        const sent = frames.filter(f => f.thumb && f.state !== 'waiting');
        sent.slice(0, Math.max(0, sent.length - unread)).forEach(f => { f.state = 'read'; });
    };
})();
