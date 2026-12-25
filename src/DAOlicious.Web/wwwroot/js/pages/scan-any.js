// The ways into /scan besides the live barcode (ADR 0095, ScanPage.razor): the shutter takes the
// camera picture as a photo, "Einfügen" takes a link, text or picture from the clipboard, and
// files can be chosen, pasted by keyboard or dropped. All of them end in the page's two forms.
// A photo with a product barcode is answered from the barcode, read here on the device
// (js/pages/scanner.js); only other photos are uploaded.
(() => {
    const page = () => document.querySelector('[data-scan-any]');
    const filesForm = () => page()?.querySelector('[data-scan-files]');
    const textForm = () => page()?.querySelector('[data-scan-form]');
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
        if (!(input instanceof HTMLInputElement) || !input.closest('[data-scan-files]') || input.files?.length !== 1) return;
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

    // A picture wins over the text beside it: a copied photo often brings its address along.
    const paste = async () => {
        say(false);
        try {
            if (!navigator.clipboard.read) {
                const text = (await navigator.clipboard.readText()).trim();
                if (text) sendText(text); else say(true);
                return;
            }
            const items = await navigator.clipboard.read();
            const pictures = items.flatMap(item => {
                const type = item.types.find(t => t.startsWith('image/'));
                return type ? [{ item, type }] : [];
            });
            if (pictures.length && filesForm()) {
                const files = await Promise.all(pictures.map(async ({ item, type }) => new File([await item.getType(type)], 'clipboard', { type })));
                sendFiles(files);
                return;
            }
            for (const type of ['text/plain', 'text/uri-list']) {
                const item = items.find(i => i.types.includes(type));
                const text = item ? (await (await item.getType(type)).text()).trim() : '';
                if (text) { sendText(text); return; }
            }
            say(true);
        } catch {
            // Refused (the "Paste" bubble was tapped away): the field takes it by hand.
            textForm()?.elements.text.focus();
        }
    };

    document.addEventListener('click', e => {
        const target = e.target instanceof Element ? e.target : null;
        if (target?.closest('[data-scan-shutter]')) shoot();
        else if (target?.closest('[data-scan-paste]')) paste();
    });

    // Back to where the scan was opened from; without a page before it the link leads home.
    window.addEventListener('click', e => {
        const back = e.target instanceof Element ? e.target.closest('[data-scan-back]') : null;
        if (!back || !window.navigation?.canGoBack || e.metaKey || e.ctrlKey || e.shiftKey) return;
        e.preventDefault();
        e.stopImmediatePropagation();
        history.back();
    }, true);

    // Keyboard paste anywhere on the page; inside the field text pastes as usual.
    document.addEventListener('paste', e => {
        if (!page() || !e.clipboardData) return;
        if (e.clipboardData.files.length && sendFiles([...e.clipboardData.files])) { e.preventDefault(); return; }
        if (e.target instanceof Element && e.target.closest('input, textarea')) return;
        const text = e.clipboardData.getData('text/plain').trim();
        if (text) { e.preventDefault(); sendText(text); }
    });

    document.addEventListener('dragover', e => { if (filesForm()) e.preventDefault(); });
    document.addEventListener('drop', e => {
        if (!filesForm() || !e.dataTransfer?.files.length) return;
        e.preventDefault();
        sendFiles([...e.dataTransfer.files]);
    });

    const arm = () => {
        const button = document.querySelector('[data-scan-paste]');
        if (button) button.hidden = !(navigator.clipboard?.read || navigator.clipboard?.readText);
    };
    window.Blazor?.addEventListener('enhancedload', arm);
    arm();
})();
