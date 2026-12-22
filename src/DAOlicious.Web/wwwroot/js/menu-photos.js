// Photos of the printed menu melt into the paper (docs/features/menu-booklet.md point 10). The fade is
// drawn into the picture itself: a CSS mask or gradient reaches the PDF as a soft mask, which Apple's
// viewer has shown as solid pink. Without script the photo ends in a straight edge.
(() => {
    // A small photo stretched across the sheet prints as mush: it takes the corner of the sheet instead.
    const sharpFrom = 800;
    // A4 width at about 200 dpi; more only makes the print slower.
    const maxWidth = 1650;
    // Where the photo starts to melt, from the top. A dark one has further to go to white and starts
    // earlier, or the fade reads as a grey band. Photos in the corner melt to the left as well.
    const fadeFrom = { light: 0.42, dark: 0.26 };
    const cornerFadeTo = 0.72;

    const originals = new WeakMap();
    const running = new Map();
    const photos = () => document.querySelectorAll('.menu-paper__photo img');

    // Eases in and out with no visible start or end.
    const ease = t => { const x = Math.min(1, Math.max(0, t)); return x * x * (3 - 2 * x); };

    // How light the part that melts is, from 0 to 1; every 40th pixel is plenty.
    const lightness = data => {
        let sum = 0;
        let count = 0;
        for (let i = Math.floor(data.length / 8) * 4; i < data.length; i += 160, count++)
            sum += data[i] * 0.3 + data[i + 1] * 0.59 + data[i + 2] * 0.11;
        return sum / count / 255;
    };

    const melt = (photo, box, small) => {
        const scale = Math.max(box.width / photo.naturalWidth, box.height / photo.naturalHeight);
        const width = Math.round(Math.min(maxWidth, Math.max(box.width, box.width / scale)));
        const height = Math.round(width * box.height / box.width);
        const canvas = document.createElement('canvas');
        canvas.width = width;
        canvas.height = height;
        const pen = canvas.getContext('2d', { alpha: false, willReadFrequently: true });
        const drawn = scale * width / box.width;
        const w = photo.naturalWidth * drawn;
        const h = photo.naturalHeight * drawn;
        // The lower part melts away, so the middle of the photo moves up a little.
        pen.drawImage(photo, (width - w) / 2, (height - h) * 0.7, w, h);
        const pixels = pen.getImageData(0, 0, width, height);
        const data = pixels.data;
        const from = fadeFrom.dark + (fadeFrom.light - fadeFrom.dark) * Math.min(1, lightness(data) * 2);
        const down = Float32Array.from({ length: height }, (_, y) => 1 - ease((y / (height - 1) - from) / (0.98 - from)));
        const across = Float32Array.from({ length: width }, (_, x) => small ? ease((x / (width - 1) - 0.02) / cornerFadeTo) : 1);
        for (let y = 0, i = 0; y < height; y++) {
            for (let x = 0; x < width; x++, i += 4) {
                const keep = down[y] * across[x];
                if (keep === 1) continue;
                data[i] = 255 - (255 - data[i]) * keep;
                data[i + 1] = 255 - (255 - data[i + 1]) * keep;
                data[i + 2] = 255 - (255 - data[i + 2]) * keep;
            }
        }
        pen.putImageData(pixels, 0, 0);
        return new Promise(done => canvas.toBlob(done, 'image/jpeg', 0.92));
    };

    const update = async img => {
        let photo = originals.get(img);
        if (!photo) {
            photo = new Image();
            photo.src = img.currentSrc || img.src;
            originals.set(img, photo);
            resized.observe(img.parentElement);
        }
        await photo.decode();
        const small = photo.naturalWidth < sharpFrom;
        img.closest('.menu-paper')?.classList.toggle('menu-paper--small', small);
        // Layout sizes: the preview scales the sheet, the paper does not.
        const box = { width: img.offsetWidth, height: img.offsetHeight };
        if (!box.width || !box.height) return;
        const shape = `${small} ${(box.width / box.height).toFixed(2)}`;
        if (img.dataset.melted === shape) return;
        const blob = await melt(photo, box, small);
        if (!blob) return;
        if (img.src.startsWith('blob:')) URL.revokeObjectURL(img.src);
        img.src = URL.createObjectURL(blob);
        img.dataset.melted = shape;
        await img.decode();
    };

    // One run per photo at a time; a photo that cannot be read stays as it is.
    const run = img => {
        const next = (running.get(img) ?? Promise.resolve()).then(() => update(img)).catch(() => { });
        running.set(img, next);
        void next.finally(() => { if (running.get(img) === next) running.delete(img); });
    };
    const resized = new ResizeObserver(entries => entries.forEach(e => e.target.querySelectorAll('img').forEach(run)));
    const all = () => photos().forEach(run);

    window.dao = window.dao || {};
    window.dao.menuPhotos = () => [...running.values()];
    document.addEventListener('DOMContentLoaded', all);
    window.Blazor?.addEventListener('enhancedload', all);
    all();
})();
