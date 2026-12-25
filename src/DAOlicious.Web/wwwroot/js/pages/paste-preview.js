// What was pasted, shown before it is added (ADR 0095, ScanEntry.razor): the recipe behind a link
// (LinkPreview.cs reads the page), the first lines of a text, or the pictures. Only then the button
// to add it exists. js/pages/scan-any.js hands over what came from the clipboard; a link or text
// the address brought along is shown when the page opens, and so is a copied recipe where the
// browser lets the page look at the clipboard without a tap.
(() => {
    const maxNameChars = 60; // like ScanEndpoints.MaxNameChars: shorter words are no recipe
    // Same link as DraftEndpoints.ShareInput.Link finds.
    const linkIn = text => text.match(/https?:\/\/[^\s<>"'“”„«»‹›]+/i)?.[0].replace(/[.,;:!?…)\]]+$/, '');
    const isPost = host => /(^|\.)(instagram|tiktok)\.com$/.test(host);

    const entry = () => document.querySelector('[data-scan-any]');
    const box = () => entry()?.querySelector('[data-scan-preview]');

    // What is shown: { from, title, text, pictures, refused, add, link, reading, sent, href }; null = the ways in.
    let shown = null;
    let looking = null; // the running look at a link
    let openedFor = null; // the address whose words were already shown

    const pause = on => {
        if (Boolean(window.dao.scanPaused) === on) return;
        window.dao.scanPaused = on;
        document.dispatchEvent(new CustomEvent('dao:scan-paused'));
    };

    const render = () => {
        const at = box();
        if (!at) return;
        at.hidden = !shown;
        const start = entry().querySelector('[data-scan-start]');
        start.hidden = Boolean(shown);
        if (shown) start.classList.add('scan-any__start--back'); // fades in once put away
        if (!shown) return;
        const put = (name, text) => {
            const el = at.querySelector(name);
            if (el.textContent !== text) el.textContent = text;
            el.hidden = !text;
        };
        put('[data-preview-from]', shown.from);
        put('[data-preview-title]', shown.title);
        put('[data-preview-text]', shown.text);
        // Grey places for picture and facts show it; the words are for screen readers.
        at.querySelector('[data-preview-text]').classList.toggle('paste-preview__text--reading', shown.reading);
        at.querySelector('[data-preview-add]').hidden = Boolean(shown.refused);
        const place = at.querySelector('[data-preview-place]');
        place.hidden = !shown.link || shown.pictures.length > 0;
        place.classList.toggle('paste-preview__place--reading', shown.reading);
        const pictures = at.querySelector('[data-preview-pictures]');
        pictures.hidden = !shown.pictures.length;
        if ([...pictures.children].map(i => i.src).join() !== shown.pictures.join()) {
            pictures.replaceChildren(...shown.pictures.map(src => Object.assign(new Image(), { src, alt: '' })));
        }
    };

    const clear = () => {
        looking?.abort();
        looking = null;
        shown?.pictures.filter(p => p.startsWith('blob:')).forEach(p => URL.revokeObjectURL(p));
        shown = null;
        render();
        pause(false);
    };

    const show = what => {
        clear();
        shown = { from: '', title: '', text: '', pictures: [], reading: false, href: location.href, ...what };
        pause(true);
        render();
        box().querySelector('[data-preview-title]').focus({ preventScroll: true });
    };

    // One long paragraph has no title of its own.
    const asText = text => {
        const [first, ...rest] = text.split('\n').map(line => line.trim()).filter(Boolean);
        return first.length > 100 ? { title: '', text } : { title: first, text: rest.join('\n') };
    };

    // A slow or silent page changes nothing: the link stands there and can be added.
    const look = async link => {
        const mine = shown;
        looking = new AbortController();
        const body = new FormData();
        body.set('url', link);
        body.set('__RequestVerificationToken', entry().querySelector('[name="__RequestVerificationToken"]').value);
        let found = {};
        try {
            const answer = await fetch(box().dataset.href, { method: 'POST', body, signal: looking.signal });
            if (answer.ok) found = await answer.json();
        } catch { /* offline, or no longer wanted */ }
        if (shown !== mine) return;
        looking = null;
        mine.reading = false;
        // A whole recipe that names a page which cannot be read: the text is added without the link.
        if (found.refusal && mine.words) {
            const { words, add } = mine;
            Object.assign(mine, asText(words), { from: found.refusal, link: false, add: () => add(words) });
            render();
            return;
        }
        mine.title = found.title ?? mine.title;
        mine.text = found.refusal ?? found.facts ?? '';
        mine.refused = found.refusal;
        if (found.image) mine.pictures = [found.image];
        render();
    };

    // `add` sends what was handed over, or the words it is called with.
    // Returns false for words that are no recipe (a number, a name): the server sorts those.
    window.dao.previewWords = (text, add, mayLook = true) => {
        if (!box()) return false;
        const link = linkIn(text);
        const canRead = Boolean(entry().querySelector('[data-scan-files]'));
        if (link) {
            let url;
            try { url = new URL(link); } catch { return false; }
            const rest = text.replace(link, '').trim();
            const from = url.hostname.replace(/^www\./, '');
            let path = url.pathname;
            try { path = decodeURI(path); } catch { /* shown as it is */ }
            path = path.replace(/^\/|\/$/g, '');
            if (!isPost(url.hostname)) {
                show({ from: path && from, title: path || from, text: mayLook ? box().dataset.textReading : '', link: true, reading: mayLook, words: canRead && rest.length > maxNameChars ? rest : null, add });
                if (mayLook) look(link);
                return true;
            }
            // Instagram without its caption needs screenshots: the server says so.
            if (!canRead || (/instagram\.com$/.test(url.hostname) && rest.length <= maxNameChars)) return false;
            show({ from, title: rest.split('\n')[0] || path, text: rest.split('\n').slice(1).join('\n').trim(), add });
            return true;
        }
        if (!canRead || (text.length <= maxNameChars && !text.includes('\n'))) return false;
        show({ ...asText(text), add });
        return true;
    };

    window.dao.previewFiles = (files, add) => {
        if (!box() || !files.length) return false;
        const pictures = files.filter(f => f.type.startsWith('image/'));
        const names = files.filter(f => !pictures.includes(f)).map(f => f.name);
        show({
            title: names.join(', ') || box().dataset.textPicture,
            pictures: pictures.map(f => URL.createObjectURL(f)),
            add,
        });
        return true;
    };

    document.addEventListener('click', e => {
        const target = e.target instanceof Element ? e.target : null;
        if (!shown) return;
        if (target?.closest('[data-preview-back]')) {
            clear();
            entry().querySelector('[data-scan-paste]:not([hidden]), [data-scan-form] textarea')?.focus({ preventScroll: true });
            return;
        }
        const button = target?.closest('[data-preview-add]');
        if (!button || shown.sent) return;
        looking?.abort(); // the import is waiting for its turn
        shown.sent = true;
        button.setAttribute('aria-busy', 'true');
        shown.add(); // offline it fails at once
    });

    window.addEventListener('dao:failed', () => {
        if (!shown) return;
        shown.sent = false;
        box()?.querySelector('[data-preview-add]').removeAttribute('aria-busy');
    });

    // The address brought a link or text along (shared, "try again"): it is shown right away.
    const open = () => {
        const form = entry()?.querySelector('[data-scan-prefilled]');
        if (!form) { openedFor = null; return; }
        if (openedFor === location.href) return;
        openedFor = location.href;
        window.dao.previewWords(form.elements.text.value.trim(), words => {
            if (words) form.elements.text.value = words;
            form.requestSubmit();
        });
    };

    const arrive = () => {
        // An answer to what was added, or another page; a live refresh keeps the preview.
        if (shown && (shown.sent || !box() || shown.href !== location.href)) clear();
        else if (shown) render();
        open();
    };

    // A copied recipe needs no tap where the browser has granted reading (Chrome).
    const lookAtClipboard = async () => {
        if (shown || !entry() || entry().querySelector('[data-scan-prefilled]')) return;
        const text = await window.dao.copiedRecipe?.();
        if (!text || shown || !entry()) return;
        window.dao.previewWords(text, (words = text) => {
            const form = entry().querySelector('[data-scan-form]');
            form.elements.text.value = words.slice(0, form.elements.text.maxLength);
            form.requestSubmit();
        });
    };

    window.Blazor?.addEventListener('enhancedload', () => { arrive(); lookAtClipboard(); });
    window.addEventListener('focus', lookAtClipboard);
    arrive();
    lookAtClipboard();
})();
