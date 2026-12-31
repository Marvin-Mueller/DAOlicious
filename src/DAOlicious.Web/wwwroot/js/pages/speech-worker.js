// Turns speech into text on this device (docs/features/family-voices.md, ADR 0091), away from the
// page so it stays usable. Started by js/pages/tell.js. Library and model come from this app only
// (SpeechFiles.cs); the sound never leaves the device.
//  in:  { base, language } once (base is a path, the library
//       finds nothing behind a full address), then { sound: Float32Array of up to 30 s at 16 kHz }
//  out: { loaded: 0..1 } while loading, { ready }, { text } per sound, { failed }
let recognise = null;

const load = async ({ base, language }) => {
    const { pipeline, env } = await import(`${base}/transformers.min.js`);
    env.allowRemoteModels = false;
    env.allowLocalModels = true;
    env.localModelPath = `${base}/`;
    // The browser's own HTTP cache may drop files this large; this store keeps them (sw.js leaves it alone).
    env.useBrowserCache = true;
    env.cacheKey = 'dao-speech';
    // It would start its WebAssembly from a blob: address, which the app's CSP does not allow.
    env.useWasmCache = false;
    // The plain build: half the size of the usual one, and older Safari cannot run that.
    env.backends.onnx.wasm.wasmPaths = {
        mjs: `${base}/ort-wasm-simd-threaded.mjs`,
        wasm: `${base}/ort-wasm-simd-threaded.wasm`,
    };
    // Several threads need a page cut off from all other sites, which the video players rule out.
    env.backends.onnx.wasm.numThreads = 1;
    const files = new Map();
    const model = await pipeline('automatic-speech-recognition', 'whisper-small', {
        dtype: 'q8',
        device: 'wasm',
        progress_callback: ({ file, loaded, total }) => {
            if (!total) return;
            files.set(file, { loaded, total });
            const all = [...files.values()];
            postMessage({ loaded: all.reduce((sum, f) => sum + f.loaded, 0) / all.reduce((sum, f) => sum + f.total, 0) });
        },
    });
    await dropOthers(base);
    recognise = async sound => (await model(sound, { language, task: 'transcribe' })).text;
};

// An earlier version's files would stay on the device for good, hundreds of megabytes each.
const dropOthers = async base => {
    try {
        const store = await caches.open('dao-speech');
        for (const file of await store.keys()) if (!new URL(file.url).pathname.startsWith(`${base}/`)) await store.delete(file);
    } catch { /* only room */ }
};

// The model sometimes gets stuck on a phrase; said three times in a row it is kept once.
const unstuck = text => text.replace(/(.{8,}?)\1{2,}/gs, '$1').trim();

onmessage = async ({ data }) => {
    try {
        if (data.sound) {
            postMessage({ text: unstuck(await recognise(data.sound)) });
        } else {
            await load(data);
            postMessage({ ready: true });
        }
    } catch (error) {
        postMessage({ failed: String(error) });
    }
};
