// One message for everything the open camera added (AddedNote.razor). Each new thing joins it and lets
// it stay a little longer; a tap leads there, a swipe or the cross takes it away, and it goes by
// itself. What was in it stays in the history.
(() => {
    const note = () => document.querySelector('[data-added-note]');
    const swipePx = 60;

    // Entries behind a part, so one undo takes back all of it: { id, count, scan }.
    const behind = new WeakMap();
    const entriesOf = row => {
        if (!behind.has(row)) {
            const count = Number(row.querySelector('[data-added-count]').textContent);
            behind.set(row, [{ id: row.querySelector('input[name="id"]').value, count: Number.isFinite(count) ? count : null }]);
        }
        return behind.get(row);
    };

    // What an undo could not take back, in the server's words.
    const tell = (at, words) => { at.querySelector('[data-added-stays]').textContent = [...new Set(words)].join(' · '); };

    const close = () => {
        const at = note();
        if (!at) return;
        at.hidden = true;
        at.querySelector('[data-added-parts]').replaceChildren();
        tell(at, []);
        said();
    };

    // The address names what a pasted list became; loading the page again must not say it once more.
    const said = () => {
        const address = new URL(location.href);
        if (!address.searchParams.has('added')) return;
        address.searchParams.delete('added');
        history.replaceState(history.state, '', address);
        // The server knows the message by its entry (AddedNote.razor): from here on it is the one without.
        note()?.setAttribute('data-permanent', 'added-');
    };
    document.addEventListener('animationend', e => {
        if (e.animationName === 'toast-out' && e.target === note()) said();
    });

    // The stay begins anew: hiding and showing starts the animations of css/calm-loading.css again.
    const play = at => {
        at.hidden = true;
        void at.offsetWidth;
        at.hidden = false;
    };

    // The number, seen and read out; a thing with a name has none.
    const show = (row, total) => {
        const [link, count] = [row.querySelector('a'), row.querySelector('[data-added-count]')];
        if (!total) return;
        link.setAttribute('aria-label', link.getAttribute('aria-label').replace(count.textContent, String(total)));
        count.textContent = String(total);
    };

    // part: what the server says about a history entry (AddedPart.cs); scan: the photo it came from.
    window.dao.added = (part, scan = null) => {
        const at = note();
        if (!at || !part) return;
        const parts = at.querySelector('[data-added-parts]');
        // A message that has faded out is over; the next one does not count it again.
        if (getComputedStyle(at).visibility === 'hidden') parts.replaceChildren();
        tell(at, []);
        const mine = { id: part.entry, count: part.count, scan };
        let row = part.count === null ? null
            : [...parts.children].find(r => r.querySelector('a').getAttribute('href') === part.href && entriesOf(r).every(e => e.count !== null));
        if (row) {
            // A further page of the same list grows its entry, which then comes with the new count.
            const entries = entriesOf(row).filter(e => e.id !== mine.id);
            behind.set(row, [...entries, mine]);
        } else {
            row = at.querySelector('[data-added-row]').content.firstElementChild.cloneNode(true);
            const sign = at.querySelector(`[data-added-icon="${CSS.escape(part.icon)}"]`);
            if (sign) row.querySelector('[data-added-sign]').replaceChildren(sign.content.cloneNode(true));
            behind.set(row, [mine]);
            parts.append(row);
        }
        const entries = behind.get(row);
        const total = entries.reduce((sum, e) => sum + (e.count ?? 0), 0);
        const link = row.querySelector('a');
        link.setAttribute('href', part.href);
        link.setAttribute('aria-label', part.words);
        row.querySelector('[data-added-count]').textContent = String(part.count ?? part.name);
        show(row, total);
        row.querySelector('form').hidden = false;
        play(at);
    };

    window.addEventListener('submit', async e => {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.matches('[data-added-undo]')) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        const row = form.closest('[data-added-part]');
        const button = form.querySelector('button');
        if (button.getAttribute('aria-busy')) return;
        button.setAttribute('aria-busy', 'true');
        const [stuck, words] = [[], []];
        try {
            while (entriesOf(row).length) {
                const [entry, ...rest] = entriesOf(row);
                const body = new FormData(form);
                body.set('id', entry.id);
                const response = await fetch(form.action, { method: 'POST', body, headers: { Accept: 'application/json' } });
                if (!response.ok) throw new Error(String(response.status));
                const { undone, stays } = await response.json();
                behind.set(row, rest);
                if (stays) words.push(stays);
                if (!undone) stuck.push(entry);
                else if (entry.scan) document.dispatchEvent(new CustomEvent('dao:added-undone', { detail: entry.scan }));
            }
            if (stuck.length) {
                // Used or changed since: it stays, and so does the way to it.
                behind.set(row, stuck);
                form.hidden = true;
                show(row, stuck.reduce((sum, e) => sum + (e.count ?? 0), 0));
            } else row.remove();
            const at = note();
            if (!at) return;
            if (!words.length && !at.querySelector('[data-added-part]')) {
                close();
                // Away from the camera there is no row that asks: the photo's own page does.
                const back = form.elements.back.value;
                if (!document.querySelector('[data-scan-keep]') && back.includes('choose')) window.Blazor.navigateTo(back);
                return;
            }
            if (words.length) play(at);
            tell(at, words);
        } catch {
            behind.set(row, [...stuck, ...entriesOf(row)]);
            button.removeAttribute('aria-busy');
            document.querySelector('[data-scan-any] [data-scan-offline]')?.removeAttribute('hidden');
        }
    }, true);

    document.addEventListener('click', e => {
        if (e.target instanceof Element && e.target.closest('[data-added-close]')) close();
    });

    let from = null;
    document.addEventListener('pointerdown', e => {
        const at = e.target instanceof Element ? e.target.closest('[data-added-note]') : null;
        from = at && e.isPrimary ? { at, x: e.clientX } : null;
    });
    document.addEventListener('pointermove', e => {
        if (from && e.isPrimary) from.at.style.translate = `${e.clientX - from.x}px 0`;
    });
    const end = e => {
        if (!from || !e.isPrimary) return;
        const { at, x } = from;
        from = null;
        at.style.translate = '';
        if (e.type === 'pointerup' && Math.abs(e.clientX - x) > swipePx) {
            // The finger may let go over a link.
            window.addEventListener('click', c => { c.preventDefault(); c.stopImmediatePropagation(); }, { capture: true, once: true, signal: AbortSignal.timeout(50) });
            close();
        }
    };
    document.addEventListener('pointerup', end);
    document.addEventListener('pointercancel', end);
})();
