// Photos of the printed menu melt into the paper (docs/features/menu-booklet.md point 10). The fade is
// drawn into the picture itself: a CSS mask or gradient reaches the PDF as a soft mask, which Apple's
// viewer has shown as solid pink. Without script the photo ends in a straight edge.
(() => {
    // A small photo stretched across the sheet prints as mush: it takes the corner of the sheet instead (the same number as in RecipePhotoFiles).
    const sharpFrom = 800;
    // A4 width at about 200 dpi; more only makes the print slower.
    const maxWidth = 1650;
    // How much of the height melts, and of the width for a photo in the corner: the background around
    // the dish, not the dish.
    const melts = 0.42;
    const cornerMelts = { width: 0.36, height: 0.3 };
    // From here on white is out of reach without a grey fog; such a photo runs into its own dark.
    const darkBelow = 0.3;

    const originals = new WeakMap();
    const running = new Map();
    const shown = new Map();
    // A tile is too small for the work to be seen.
    const photos = () => document.querySelectorAll(':not(.cover-tile) > .menu-paper .menu-paper__photo img');

    // Eases in and out with no visible start or end.
    const ease = t => { const x = Math.min(1, Math.max(0, t)); return x * x * (3 - 2 * x); };

    const lightness = c => (c[0] * 0.3 + c[1] * 0.59 + c[2] * 0.11) / 255;

    // The colour around the dish: the middle of what the lower corners show.
    const edgeColour = photo => {
        const side = 24;
        const canvas = document.createElement('canvas');
        canvas.width = side;
        canvas.height = side;
        const pen = canvas.getContext('2d', { alpha: false, willReadFrequently: true });
        pen.drawImage(photo, 0, 0, side, side);
        const corners = [0, side - 4].flatMap(x => {
            const data = pen.getImageData(x, side - 9, 4, 9).data;
            return Array.from({ length: data.length / 4 }, (_, i) => [...data.subarray(i * 4, i * 4 + 3)]);
        });
        corners.sort((a, b) => lightness(a) - lightness(b));
        return corners[Math.floor(corners.length / 2)];
    };

    // White on it has to stay easy to read.
    const deepen = colour => colour.map(v => v * Math.min(1, 0.12 / Math.max(lightness(colour), 0.01)));

    const melt = (photo, box, small, dark, name) => {
        const paper = dark ? deepen(edgeColour(photo)) : [255, 255, 255];
        // On paper the photo fills its box; a dark one ends under the name, in the corner it takes the whole height.
        const frame = small && dark
            ? { left: box.width * 0.36, width: box.width * 0.64, height: box.height }
            : { left: 0, width: box.width, height: dark ? box.height - name * 0.7 : box.height };
        const scale = Math.max(frame.width / photo.naturalWidth, frame.height / photo.naturalHeight);
        const width = Math.round(Math.min(maxWidth, Math.max(box.width, box.width / scale)));
        const zoom = width / box.width;
        const height = Math.round(box.height * zoom);
        const canvas = document.createElement('canvas');
        canvas.width = width;
        canvas.height = height;
        const pen = canvas.getContext('2d', { alpha: false, willReadFrequently: true });
        pen.fillStyle = `rgb(${paper.map(Math.round).join()})`;
        pen.fillRect(0, 0, width, height);
        const w = photo.naturalWidth * scale;
        const h = photo.naturalHeight * scale;
        pen.save();
        pen.scale(zoom, zoom);
        pen.beginPath();
        pen.rect(frame.left, 0, frame.width, frame.height);
        pen.clip();
        // The lower part melts away, so the middle of the photo moves up a little.
        pen.drawImage(photo, frame.left + (frame.width - w) / 2, (frame.height - h) * 0.7, w, h);
        pen.restore();
        const pixels = pen.getImageData(0, 0, width, height);
        const data = pixels.data;
        const end = frame.height * zoom;
        const tall = small ? cornerMelts.height : dark ? melts * 0.7 : melts;
        const start = end * (1 - tall);
        const down = Float32Array.from({ length: height }, (_, y) => 1 - ease((y - start) / (end * 0.98 - start)));
        const left = frame.left * zoom;
        const across = Float32Array.from({ length: width }, (_, x) =>
            small ? ease((x - left) / (frame.width * zoom * cornerMelts.width) - 0.03) : 1);
        for (let y = 0, i = 0; y < height; y++) {
            for (let x = 0; x < width; x++, i += 4) {
                const keep = down[y] * across[x];
                if (keep === 1) continue;
                for (let c = 0; c < 3; c++) data[i + c] = paper[c] + (data[i + c] - paper[c]) * keep;
            }
        }
        pen.putImageData(pixels, 0, 0);
        return new Promise(done => canvas.toBlob(done, 'image/jpeg', 0.92));
    };

    const release = img => {
        if (shown.has(img)) URL.revokeObjectURL(shown.get(img));
        shown.delete(img);
    };

    const update = async img => {
        let photo = originals.get(img);
        // Anything but our own picture is an address from the server: another photo may have been chosen.
        const sent = () => (img.src.startsWith('blob:') ? null : img.src);
        if (!photo || (sent() && sent() !== photo.src)) {
            photo = new Image();
            photo.src = img.src;
            originals.set(img, photo);
            delete img.dataset.melted;
            resized.observe(img.parentElement);
        }
        await photo.decode();
        const small = photo.naturalWidth < sharpFrom;
        const sheet = img.closest('.menu-paper');
        const unlit = lightness(edgeColour(photo)) < darkBelow;
        // A book's cover has its name on the paper below the photo, where white would be lost: a dark photo keeps its edge.
        const edged = unlit && sheet.classList.contains('cookbook-cover');
        const dark = unlit && !edged;
        // The overview has room for a large photo or none. The server leaves a small one out already (RecipePhotoFiles),
        // so this is for a file whose size it could not read.
        const bare = small && sheet.classList.contains('menu-cover');
        sheet.classList.toggle('menu-paper--bare', bare);
        if (bare || edged) {
            sheet.classList.remove('menu-paper--small', 'menu-paper--dark');
            return;
        }
        sheet.classList.toggle('menu-paper--small', small);
        sheet.classList.toggle('menu-paper--dark', dark);
        const name = dark ? sheet.querySelector('.menu-paper__name').offsetHeight : 0;
        sheet.style.setProperty('--menu-name', `${name}px`);
        // Layout sizes: the preview scales the sheet, the paper does not.
        const box = { width: img.offsetWidth, height: img.offsetHeight };
        if (!box.width || !box.height) return;
        const shape = [small, dark, box.width, box.height, name].join(' ');
        if (img.dataset.melted === shape && !sent()) return;
        const blob = await melt(photo, box, small, dark, name);
        // Changed while it was melting: the next run, already waiting, takes the new one.
        if (!blob || (sent() && sent() !== photo.src)) return;
        release(img);
        const own = URL.createObjectURL(blob);
        img.src = own;
        shown.set(img, own);
        img.dataset.melted = shape;
        await img.decode();
    };

    // One photo after the other: a cookbook has dozens, and a phone cannot hold that many canvases at once.
    // A photo that cannot be read stays as it is.
    let last = Promise.resolve();
    const run = img => {
        const next = last.then(() => update(img)).catch(() => { });
        last = next;
        running.set(img, next);
        void next.finally(() => { if (running.get(img) === next) running.delete(img); });
    };
    const resized = new ResizeObserver(entries => entries.forEach(e => e.target.querySelectorAll('img').forEach(run)));
    const all = () => {
        // Sheets switched off or left behind still hold their pictures.
        [...shown.keys()].filter(img => !img.isConnected).forEach(release);
        photos().forEach(run);
    };

    // The first sheet comes in anew when its look, name or picture changed: by a sentence, a tap or "Undo".
    const face = () => {
        const sheet = document.querySelector('.menu-sheets--first');
        if (!sheet) return null;
        const picture = sheet.querySelector('.menu-paper__art')?.getAttribute('src') ?? sheet.querySelector('.menu-paper__photo')?.dataset.permanent;
        return [location.pathname, sheet.className.replace(' menu-sheets--new', ''), sheet.textContent.trim(), picture].join('|');
    };
    let shownFace = face();
    const renew = () => {
        const next = face();
        const changed = next && shownFace?.startsWith(`${location.pathname}|`) && next !== shownFace;
        shownFace = next;
        const sheet = document.querySelector('.menu-sheets--first');
        sheet?.classList.remove('menu-sheets--new');
        if (!changed) return;
        void sheet.offsetWidth; // so the motion starts again when the last one is still running
        sheet.classList.add('menu-sheets--new');
    };

    window.dao = window.dao || {};
    window.dao.menuPhotos = () => [...running.values()];
    document.addEventListener('DOMContentLoaded', all);
    window.Blazor?.addEventListener('enhancedload', () => { all(); renew(); });
    all();
})();
