// The shared components call the web platform's own APIs for sharing and vibrating and confirm with
// details.confirm. In the app the device answers instead (ADR 0088, point 1), so a component needs no
// second version for the app. DeviceBridge.cs is the other end.
(() => {
    const toggles = 'input[type="checkbox"], input[type="radio"]';
    let device = null;
    let tapped = null;

    const call = (method, ...args) => device.invokeMethodAsync(method, ...args);
    const vibrate = strong => { call('Vibrate', strong).catch(() => { }); };

    // The title names what goes ("Discard (Pumpkin soup)"), which the page may only tell screen
    // readers, for an icon alone in its aria-label; the button stays short.
    const textOf = (element, short = false) => {
        const label = element?.getAttribute('aria-label') ?? '';
        if (!element || (label && !short)) return label;
        const copy = element.cloneNode(true);
        if (short) copy.querySelectorAll('.visually-hidden').forEach(part => part.remove());
        return copy.textContent.replace(/\s+/g, ' ').trim() || label;
    };

    const canShare = data => Boolean(data && !data.files?.length && (data.text || data.url));

    const share = async data => {
        if (!canShare(data)) throw new TypeError('Only text and links can be shared.');
        // iPad and Mac open the share sheet as a popover that points at the button.
        const box = tapped?.isConnected ? tapped.getBoundingClientRect() : new DOMRect();
        await call('ShareAsync', data.title ?? '', data.text ?? '', data.url ?? '', box.x, box.y, box.width, box.height);
    };

    const asking = new WeakSet(); // a second tap must neither ask nor send again

    const confirm = async box => {
        if (asking.has(box)) return;
        asking.add(box);
        const form = box.querySelector('form');
        const submit = form.querySelector('[type="submit"]');
        const title = textOf(box.querySelector(':scope > summary'));
        const hint = textOf(box.querySelector(':scope > .hint'));
        try {
            if (await call('ConfirmAsync', title, hint, textOf(submit, true))) form.requestSubmit(submit);
        } catch {
            box.open = true; // no native question: the page asks itself
        } finally {
            asking.delete(box);
        }
    };

    const onClick = e => {
        if (!(e.target instanceof Element)) return;
        tapped = e.target.closest('button, a, summary');
        const box = tapped?.matches('details.confirm > summary') ? tapped.parentElement : null;
        // A confirmation that asks for more than yes or no keeps its form.
        if (box?.querySelector('form') && !box.querySelector('input:not([type="hidden"]), select, textarea')) {
            e.preventDefault();
            confirm(box);
        } else if (tapped?.matches('button[aria-pressed]')) {
            vibrate(false);
        }
    };

    window.daoDevice = {
        connect(bridge) {
            device = bridge;
            const own = value => ({ value, configurable: true });
            Object.defineProperties(navigator, {
                share: own(share),
                canShare: own(canShare),
                // One short buzz is a tick, a pattern asks for attention (a finished timer).
                vibrate: own(pattern => {
                    const strong = Array.isArray(pattern) && pattern.length > 1;
                    if (strong || Number(pattern) > 0) vibrate(strong);
                    return true;
                }),
            });
            document.addEventListener('click', onClick, true);
            document.addEventListener('change', e => {
                if (e.target instanceof Element && e.target.matches(toggles)) vibrate(false);
            }, true);
        },
        // A place on the page already shown, asked for from outside it. The scripts of the page
        // follow the address, but Blazor changes it without a hashchange.
        jump(path) {
            history.replaceState(history.state, '', path);
            window.dispatchEvent(new HashChangeEvent('hashchange'));
        },
    };
})();
