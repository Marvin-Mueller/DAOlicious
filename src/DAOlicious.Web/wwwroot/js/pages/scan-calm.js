// Looks at camera pictures without sending them anywhere: is there writing in it, is it held still,
// is it something new? Used by js/pages/auto-shutter.js, which takes the photo by itself (ADR 0095).
// The looking itself is done beside the page, in js/pages/scan-worker.js.
(() => {
    const [width, height] = [640, 480]; // the size js/pages/scan-worker.js looks for letters in
    const againMs = 20_000; // after a worker that did not load, or broke
    let eyes = null;
    let notBefore = -Infinity;

    /** What the part of the picture the person sees (object-fit: cover) shows; null without a picture or a worker. */
    window.dao.lookAt = async (source, shape = width / height) => {
        const [w, h] = [source.videoWidth ?? source.width, source.videoHeight ?? source.height];
        if (!w || !h || source.readyState < 2 || performance.now() < notBefore) return null;
        const [cutW, cutH] = shape > w / h ? [w, w / shape] : [h * shape, h];
        const mine = eyes ??= window.dao.pictureWorker();
        try {
            return await mine.ask('writing', source, { cut: { x: (w - cutW) / 2, y: (h - cutH) / 2, width: cutW, height: cutH }, width, height });
        } catch {
            mine.end();
            if (eyes === mine) eyes = null;
            notBefore = performance.now() + againMs;
            return null;
        }
    };

    /** How far two looks are apart, without the light getting brighter or darker. */
    window.dao.lookDiffers = (a, b) => a.coarse.reduce((sum, v, i) => sum + Math.abs(v - b.coarse[i]), 0) / a.coarse.length;
})();
