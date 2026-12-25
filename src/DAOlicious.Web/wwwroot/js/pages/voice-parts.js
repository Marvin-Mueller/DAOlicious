// The parts of a recording, kept on this device (IndexedDB) until they are stored or no longer
// wanted: for the recorder (js/pages/voice-recorder.js) and for a told recipe (js/pages/tell.js).
// "of" names household and recipe; each recording has its own id.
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
        // Under another name, part by part: each is in one place at any moment.
        move: async (from, to, id) => {
            for (const part of await inParts('readonly', store => store.getAll(oneOf(from, id))) ?? []) {
                await inParts('readwrite', store => { store.put({ ...part, of: to }); return store.delete([from, id, part.n]); });
            }
        },
        dropOlder: (of, id) => inParts('readwrite', store => store.delete(IDBKeyRange.bound([of], [of, id]))),
        newest: of => read(allOf(of)),
        one: (of, id) => read(oneOf(of, id)),
    };
})();
