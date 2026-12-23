// Reorder by drag (SortableJS, ADR 0085 point 3) for lists ordered by hand: [data-reorder] with a
// grip per row ([data-reorder-grip], hidden without this script). Dropping a row tells the list
// ("dao:reordered", js/recipe-rows.js renumbers its fields); a list the server stores names a form
// in data-reorder-form, whose fields "item" and "to" get the row's key and its new place. Other
// ways to move a row stay next to the grip, a drag is never the only one.
(() => {
    let library = null;
    const load = src => library ??= new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = src;
        script.onload = () => resolve(window.Sortable);
        script.onerror = () => { library = null; script.remove(); reject(new Error('sortable')); };
        document.head.append(script);
    });

    // A list that shows places ("1, 2, 3") counts again at once, not when the answer is in.
    const count = list => list.querySelectorAll('[data-reorder-pos]').forEach((el, i) => { el.textContent = String(i + 1); });
    const putBack = (list, before) => { list.append(...before); count(list); };

    // A drop the server has not confirmed yet: the list takes no other drag until then, and gets
    // its old order back when the save does not go through.
    let saving = null;
    const settle = undo => {
        if (!saving) return;
        const { list, before, watch } = saving;
        saving = null;
        watch.disconnect();
        delete list.dataset.saving;
        window.Sortable.get(list)?.option('disabled', false);
        if (undo) putBack(list, before);
    };

    const send = (list, form, row, to, before) => {
        form.querySelector('[data-reorder-item]').value = row.dataset.reorderKey;
        form.querySelector('[data-reorder-to]').value = String(to);
        // js/app.js stops a submit that cannot go out (offline) and says so.
        let stopped = false;
        form.addEventListener('submit', e => { stopped = e.defaultPrevented; }, { once: true });
        form.requestSubmit();
        if (stopped) { putBack(list, before); return; }
        // js/app.js takes "busy" off the form when the save failed or took too long; a page patch
        // does too, and is then followed by enhancedload, which has settled this already.
        const watch = new MutationObserver(() => {
            if (form.getAttribute('aria-busy') !== 'true') setTimeout(() => { if (saving?.watch === watch) settle(true); });
        });
        saving = { list, before, watch };
        list.dataset.saving = '';
        window.Sortable.get(list).option('disabled', true);
        watch.observe(form, { attributeFilter: ['aria-busy'] });
    };

    // In a sheet the lifted copy cannot stay a plain child: the glass blur makes the sheet the frame
    // of a fixed element, the copy would scroll with it and, held at the lower edge, lengthen it
    // without end. So it becomes a popover of its own, above the sheet and outside its scrolling,
    // and follows the finger by itself (css/reorder.css switches the library's own way off).
    let letGo = null;
    const finger = e => e.touches?.[0] ?? e; // some Safari versions hand the library touch events
    const carryAboveSheet = (lifted, row, start, now) => {
        if (!lifted?.showPopover || !row.closest('[popover]')) return;
        const from = row.getBoundingClientRect();
        const follow = to => {
            lifted.style.left = `${from.left + to.clientX - start.clientX}px`;
            lifted.style.top = `${from.top + to.clientY - start.clientY}px`;
        };
        lifted.style.position = 'fixed'; // absolute on iOS
        lifted.popover = 'manual';
        lifted.showPopover();
        follow(now);
        document.addEventListener('pointermove', follow, { capture: true, passive: true });
        letGo = () => document.removeEventListener('pointermove', follow, { capture: true });
    };

    // An answer on its way (a tap on up or down) patches the rows in place: a row held meanwhile
    // would carry another key when it is dropped.
    const answerOnItsWay = () => document.querySelector('[aria-busy="true"]:not([data-tap-kept])') !== null;

    const start = (Sortable, list) => {
        if (Sortable.get(list)) return;
        let touched = null; // where the finger took the row
        let before = []; // the rows as they stood, before the library adds its lifted copy
        Sortable.create(list, {
            handle: '[data-reorder-grip]',
            filter: answerOnItsWay,
            preventOnFilter: false, // only the drag is held back, not the tap
            // One look everywhere, and the browser's own drag cannot carry a row out of the page.
            forceFallback: true,
            fallbackTolerance: 4, // below this a touch on the grip stays a tap
            animation: matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 200,
            ghostClass: 'is-gap',
            fallbackClass: 'is-lifted',
            onChoose: e => { touched = finger(e.originalEvent); before = [...list.children]; },
            onStart: e => {
                carryAboveSheet(Sortable.ghost, e.item, touched, finger(e.originalEvent));
                navigator.vibrate?.(8);
            },
            onEnd: e => {
                letGo?.();
                letGo = null;
                if (e.oldIndex === e.newIndex) return;
                count(list);
                const form = document.getElementById(list.dataset.reorderForm);
                if (form) send(list, form, e.item, e.newIndex, before);
                list.dispatchEvent(new CustomEvent('dao:reordered', { bubbles: true }));
            },
        });
    };

    const scan = () => document.querySelectorAll('[data-reorder]').forEach(list => {
        load(list.dataset.reorder).then(Sortable => {
            start(Sortable, list);
            list.querySelectorAll('[data-reorder-grip][hidden]').forEach(grip => { grip.hidden = false; });
        }).catch(() => { /* not loaded: the other ways to move a row are there */ });
    });

    window.Blazor?.addEventListener('enhancedload', () => { settle(false); scan(); });
    scan();
})();
