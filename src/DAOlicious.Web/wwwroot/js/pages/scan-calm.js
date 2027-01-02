// Looks at camera pictures without sending them anywhere: is there writing in it, is it held still,
// is it something new? Used by js/pages/auto-shutter.js, which takes the photo by itself (ADR 0095).
// The looking itself is done beside the page, in js/pages/scan-worker.js.
(() => {
    const [width, height] = [640, 480]; // the size js/pages/scan-worker.js looks for letters in
    let eyes = null;

    /** What the part of the picture the person sees (object-fit: cover) shows; null before the camera has a picture. */
    window.dao.lookAt = async (source, shape = width / height) => {
        const [w, h] = [source.videoWidth ?? source.width, source.videoHeight ?? source.height];
        if (!w || !h) return null;
        const [cutW, cutH] = shape > w / h ? [w, w / shape] : [h * shape, h];
        eyes ??= window.dao.pictureWorker();
        return eyes('writing', source, { cut: { x: (w - cutW) / 2, y: (h - cutH) / 2, width: cutW, height: cutH }, width, height });
    };

    /** How far two looks are apart, without the light getting brighter or darker. */
    window.dao.lookDiffers = (a, b) => a.coarse.reduce((sum, v, i) => sum + Math.abs(v - b.coarse[i]), 0) / a.coarse.length;
})();
