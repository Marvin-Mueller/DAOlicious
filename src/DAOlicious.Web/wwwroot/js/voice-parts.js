// The parts of a recording, kept on this device (IndexedDB) until they are stored or no longer
// wanted: for the recorder (js/pages/voice-recorder.js) and for a told recipe (js/pages/tell.js).
// "of" names household and recipe; each recording has its own id.
// In the bundle, not a page script: the recipe page has no room for another file (e2e/perf-budget.json).
(() => {
    let opened = null;
    const database = () => opened ??= new Promise((resolve, reject) => {
        const request = indexedDB.open('dao-voice', 1);
        request.onupgradeneeded = () => request.result.createObjectStore('parts', { keyPath: ['of', 'id', 'n'] });
        request.onsuccess = () => resolve(request.result);
        request.onerror = () => { opened = null; reject(request.error); };
    });
    // Without storage (private mode, full device) the recording still works, only unprotected.
    const inParts = async (mode, work) => {
        try {
            const store = (await database()).transaction('parts', mode).objectStore('parts');
            const request = work(store);
            return await new Promise((resolve, reject) => {
                store.transaction.oncomplete = () => resolve(request.result);
                store.transaction.onerror = () => reject(store.transaction.error);
                store.transaction.onabort = () => reject(store.transaction.error);
            });
        } catch {
            return null;
        }
    };
    const allOf = of => IDBKeyRange.bound([of], [of, []]);
    const oneOf = (of, id) => IDBKeyRange.bound([of, id], [of, id, []]);
    // Sorted by id and number: the last recording is the newest.
    const read = async range => {
        const parts = await inParts('readonly', store => store.getAll(range));
        if (!parts?.length) return null;
        const { id, type } = parts.at(-1);
        return { id, blob: new Blob(parts.filter(p => p.id === id).map(p => p.data), { type }) };
    };

    window.dao.voiceParts = {
        put: (of, id, n, data, type) => inParts('readwrite', store => store.put({ of, id, n, data, type })),
        drop: of => inParts('readwrite', store => store.delete(allOf(of))),
        dropOne: (of, id) => inParts('readwrite', store => store.delete(oneOf(of, id))),
        // Under another name, all parts at once: an app closed half way leaves them where they were. "moved" is when.
        move: (from, to, id) => inParts('readwrite', store => {
            const found = store.getAll(oneOf(from, id));
            found.onsuccess = () => {
                store.delete(oneOf(from, id));
                for (const part of found.result) store.put({ ...part, of: to, moved: Date.now() });
            };
            return found;
        }),
        // Those moved here before the given time, but never the one named.
        dropOlder: async (of, time, except) => {
            const old = (await inParts('readonly', store => store.getAll(allOf(of))) ?? []).filter(p => p.id !== except && p.moved < time);
            for (const id of new Set(old.map(p => p.id))) await inParts('readwrite', store => store.delete(oneOf(of, id)));
        },
        newest: of => read(allOf(of)),
        one: (of, id) => read(oneOf(of, id)),
    };
})();
