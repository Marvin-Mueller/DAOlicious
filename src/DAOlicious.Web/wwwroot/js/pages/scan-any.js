// The ways into /scan and /import besides the live barcode (ADR 0095, ScanEntry.razor): the shutter
// takes the camera picture as a photo, "Einfügen" takes a link, text or picture from the clipboard
// (js/pages/clipboard.js), and files can be chosen, pasted by keyboard or dropped. All of them end in the page's two forms.
// What was pasted and would become a recipe is shown first (js/pages/paste-preview.js).
// On /scan a photo with a product barcode is answered from the barcode, read here on the device
// (js/pages/scanner.js); only other photos are uploaded.
(() => {
    const page = () => document.querySelector('[data-scan-any]');
    const filesForm = () => page()?.querySelector('[data-scan-files]');
    const textForm = () => page()?.querySelector('[data-scan-form]');
    const isRecipe = () => page()?.dataset.scanAny === 'recipe';
    const checked = new WeakSet(); // choices already searched for a barcode

    const say = nothing => {
        const status = page()?.querySelector('[data-scan-nothing]');
        if (status) status.textContent = nothing ? status.dataset.text : '';
    };

    const sendText = text => {
        const form = textForm();
        if (!form) return;
        form.elements.text.value = text.slice(0, form.elements.text.maxLength);
        form.requestSubmit();
    };

    // Hands files to the file input, as if they had been chosen: js/app.js shrinks and sends them.
    const sendFiles = files => {
        const input = filesForm()?.elements.files;
        if (!input || !files.length) return false;
        const chosen = new DataTransfer();
        files.forEach(f => chosen.items.add(f));
        input.files = chosen.files;
        input.dispatchEvent(new Event('change', { bubbles: true }));
        return true;
    };

    // The preview hands back what the person wants to add.
    const showWords = (text, look) => window.dao.previewWords?.(text, (words = text) => sendText(words), look);
    const urlIn = text => {
        // A full stop behind the link ends the sentence, not the address (like linkIn in paste-preview.js).
        try { return new URL(text.match(/https?:\/\/[^\s<>"'“”„«»‹›]+/i)?.[0].replace(/[.,;:!?…)\]]+$/, '')); } catch { return null; }
    };
    // The link of an invitation is a secret: js/invite-code.js opens it, it is never sent as words.
    const openInvitation = text => window.dao.openInvitation(urlIn(text)?.href.replace(/\/$/, '') ?? '');
    const takeWords = text => { if (!openInvitation(text) && !showWords(text)) sendText(text); };
    // Packages carry the maker's Instagram page as a QR code: only a post can hold a recipe.
    window.dao.knowsCode = link => {
        const url = urlIn(link);
        return url !== null && (!/(^|\.)instagram\.com$/.test(url.hostname) || /\/(p|reels?|tv)\/[^/]+/.test(url.pathname));
    };
    // A QR code only passed through the picture (js/pages/scanner.js): its page, perhaps a link that
    // works once, is not read before the person adds it. What cannot be shown (an Instagram post
    // without its caption) is answered by the server, which says that it needs screenshots.
    // The host's page has no such look (ScanEntry.CheckAt): there the link waits in the field.
    window.dao.takeCode = link => {
        if (openInvitation(link)) return;
        if (!page()?.querySelector('[data-scan-preview]')) {
            openField().value = link;
            openField().scrollIntoView({ block: 'nearest' });
        } else if (!showWords(link, false)) sendText(link);
    };
    const takeFiles = files => (isRecipe() && filesForm() && window.dao.previewFiles?.(files, () => sendFiles(files))) || sendFiles(files);

    const openField = () => {
        const form = textForm();
        form?.classList.add('is-open');
        return form?.elements.text;
    };

    // On a phone the picture covers the page (css/scan-any.css). Typing brings the page back, until
    // another page is opened; a refresh of the page takes the mark away, so it is put on again.
    let small = null;
    const showPage = () => {
        small = location.pathname;
        page()?.toggleAttribute('data-scan-small', true);
    };

    const barcodeIn = async file => {
        if (!file.type.startsWith('image/')) return null;
        try {
            const bitmap = await createImageBitmap(file, { imageOrientation: 'from-image' });
            try { return await window.dao.readBarcode?.(bitmap) ?? null; } finally { bitmap.close(); }
        } catch {
            return null; // not readable here: the server says what it is
        }
    };

    // Ahead of js/app.js (capture on window): one photo is searched for a barcode first.
    window.addEventListener('change', async e => {
        const input = e.target;
        if (!(input instanceof HTMLInputElement) || isRecipe() || !input.closest('[data-scan-files]') || input.files?.length !== 1) return;
        const [file] = input.files;
        if (checked.has(file)) return;
        e.stopImmediatePropagation();
        checked.add(file);
        say(false);
        const label = input.closest('label');
        label?.setAttribute('aria-busy', 'true');
        const code = await barcodeIn(file);
        label?.removeAttribute('aria-busy');
        if (!input.isConnected) return;
        if (code) {
            input.value = '';
            sendText(code);
        } else {
            input.dispatchEvent(new Event('change', { bubbles: true }));
        }
    }, true);

    const shoot = async () => {
        const video = page()?.querySelector('[data-scan-view] video');
        if (!video?.videoWidth) return;
        const canvas = document.createElement('canvas');
        canvas.width = video.videoWidth;
        canvas.height = video.videoHeight;
        canvas.getContext('2d').drawImage(video, 0, 0);
        const blob = await new Promise(resolve => canvas.toBlob(resolve, 'image/jpeg', 0.9));
        if (blob) sendFiles([new File([blob], 'scan.jpg', { type: 'image/jpeg' })]);
    };

    // null: refused (the "Paste" bubble was tapped away), so the field takes it by hand.
    const take = content => {
        say(false);
        if (!content) { showPage(); openField()?.focus(); }
        else if (content.files.length && filesForm()) takeFiles(content.files);
        else if (content.text) takeWords(content.text);
        else say(true);
    };

    const paste = async () => {
        let content = null;
        try { content = await window.dao.readClipboard(); } catch { /* refused */ }
        if (page()) take(content);
    };

    document.addEventListener('click', e => {
        const target = e.target instanceof Element ? e.target : null;
        if (target?.closest('[data-scan-shutter]')) shoot();
        else if (target?.closest('[data-scan-paste]')) paste();
        else if (target?.closest('[data-scan-type]')) { showPage(); openField()?.focus(); }
    });

    // Back to where the scan was opened from; without a page before it the link leads home.
    window.addEventListener('click', e => {
        const back = e.target instanceof Element ? e.target.closest('[data-scan-back]') : null;
        if (!back || !window.navigation?.canGoBack || e.metaKey || e.ctrlKey || e.shiftKey) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        history.back();
    }, true);

    // Keyboard paste anywhere on the page. Into the empty field of words it is shown like any other
    // paste; in a field with words, or any other field, text pastes as usual.
    document.addEventListener('paste', e => {
        if (!page() || !e.clipboardData) return;
        if (e.clipboardData.files.length && takeFiles([...e.clipboardData.files])) { e.preventDefault(); return; }
        const text = e.clipboardData.getData('text/plain').trim();
        if (!text) return;
        const field = e.target instanceof Element ? e.target.closest('input, textarea') : null;
        if (!field) { e.preventDefault(); takeWords(text); }
        else if (field === textForm()?.elements.text && !field.value.trim() && (openInvitation(text) || showWords(text))) e.preventDefault();
    });

    document.addEventListener('dragover', e => { if (filesForm()) e.preventDefault(); });
    document.addEventListener('drop', e => {
        if (!filesForm() || !e.dataTransfer?.files.length) return;
        e.preventDefault();
        takeFiles([...e.dataTransfer.files]);
    });

    const arm = () => {
        // A link to a part of the page, such as the open drafts, wants to be read.
        if (page() && location.hash) small = location.pathname;
        else if (!page() || small !== location.pathname) small = null;
        page()?.toggleAttribute('data-scan-small', Boolean(small));
        const button = document.querySelector('[data-scan-paste]');
        if (!button) return;
        button.dataset.asked = '';
        button.hidden = !(navigator.clipboard?.read || navigator.clipboard?.readText);
        if (button.hidden) openField();
    };
    // A refused try answers below the camera, out of sight on a phone: the field comes into view.
    let refusal = null;
    const showRefusal = () => {
        const form = textForm();
        const field = form?.elements.text;
        const now = field?.getAttribute('aria-invalid') === 'true' ? form.elements.__tries?.value : null;
        if (now && now !== refusal) {
            field.focus({ preventScroll: true });
            form.scrollIntoView({ block: 'center' });
        }
        refusal = now;
    };

    const arrive = () => { arm(); showRefusal(); };
    window.Blazor?.addEventListener('enhancedload', arrive);
    arrive();
})();
