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

    const send = (list, row, to) => {
        const form = document.getElementById(list.dataset.reorderForm);
        if (!form) return true;
        if (!navigator.onLine) return false;
        form.querySelector('[data-reorder-item]').value = row.dataset.reorderKey;
        form.querySelector('[data-reorder-to]').value = String(to);
        form.requestSubmit();
        return true;
    };

    const start = (Sortable, list) => {
        if (Sortable.get(list)) return;
        let next = null; // the row that followed before the drag
        Sortable.create(list, {
            handle: '[data-reorder-grip]',
            // One look everywhere, and the browser's own drag cannot carry a row out of the page.
            forceFallback: true,
            fallbackTolerance: 4, // below this a touch on the grip stays a tap
            animation: matchMedia('(prefers-reduced-motion: reduce)').matches ? 0 : 200,
            ghostClass: 'is-gap',
            fallbackClass: 'is-lifted',
            onStart: e => { next = e.item.nextElementSibling === e.clone ? e.clone.nextElementSibling : e.item.nextElementSibling; navigator.vibrate?.(8); },
            onEnd: e => {
                if (e.oldIndex === e.newIndex) return;
                // Offline the place cannot be stored: the row goes back rather than pretend.
                if (!send(list, e.item, e.newIndex)) { list.insertBefore(e.item, next); return; }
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

    window.Blazor?.addEventListener('enhancedload', scan);
    scan();
})();
