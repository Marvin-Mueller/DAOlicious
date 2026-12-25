// Looks at camera pictures without sending them anywhere: is there writing in it, is it held still,
// is it something new? Used by js/pages/auto-shutter.js, which takes the photo by itself (ADR 0095).
// Writing is found by its letters: small spots that stand out from the ground around them, about equally
// high, close together, on one line. Cloth, gravel, grass, food and faces have spots, but not in rows.
(() => {
    const [width, height] = [640, 480];
    const cell = 32;
    const [columns, rows] = [width / cell, height / cell];
    const around = 16; // the ground a pixel is compared with reaches this far
    const contrast = 16;
    const [lowest, highest] = [6, 64]; // letters, in pixels of the reduced picture
    const canvas = document.createElement('canvas');
    [canvas.width, canvas.height] = [width, height];
    let context = null;

    // The part of the picture the person sees (object-fit: cover).
    const draw = (source, shape) => {
        const [w, h] = [source.videoWidth ?? source.width, source.videoHeight ?? source.height];
        if (!w || !h) return null;
        const [cutW, cutH] = shape > w / h ? [w, w / shape] : [h * shape, h];
        context ??= canvas.getContext('2d', { willReadFrequently: true });
        context.drawImage(source, (w - cutW) / 2, (h - cutH) / 2, cutW, cutH, 0, 0, width, height);
        const pixels = context.getImageData(0, 0, width, height).data;
        const grey = new Uint8Array(width * height);
        for (let i = 0, p = 0; i < grey.length; i++, p += 4) grey[i] = (pixels[p] * 77 + pixels[p + 1] * 150 + pixels[p + 2] * 29) >> 8;
        return grey;
    };

    // 1 where a pixel is darker than its surroundings, 2 where it is lighter.
    const standOut = grey => {
        const sums = new Uint32Array((width + 1) * (height + 1));
        for (let y = 0; y < height; y++) {
            let line = 0;
            for (let x = 0; x < width; x++) {
                line += grey[y * width + x];
                sums[(y + 1) * (width + 1) + x + 1] = sums[y * (width + 1) + x + 1] + line;
            }
        }
        const marks = new Uint8Array(width * height);
        for (let y = 0; y < height; y++) {
            const [top, bottom] = [Math.max(0, y - around), Math.min(height, y + around)];
            for (let x = 0; x < width; x++) {
                const [left, right] = [Math.max(0, x - around), Math.min(width, x + around)];
                const sum = sums[bottom * (width + 1) + right] - sums[top * (width + 1) + right]
                    - sums[bottom * (width + 1) + left] + sums[top * (width + 1) + left];
                const step = grey[y * width + x] - sum / ((bottom - top) * (right - left));
                marks[y * width + x] = step < -contrast ? 1 : step > contrast ? 2 : 0;
            }
        }
        return marks;
    };

    // The connected spots of one kind that are as big as letters or short words.
    const spotsOf = (marks, kind) => {
        const seen = new Uint8Array(marks.length);
        const stack = new Int32Array(marks.length);
        const spots = [];
        for (let start = 0; start < marks.length; start++) {
            if (marks[start] !== kind || seen[start]) continue;
            let [size, count] = [1, 0];
            let [left, right, top, bottom] = [width, 0, height, 0];
            stack[0] = start;
            seen[start] = 1;
            while (size) {
                const at = stack[--size];
                const [x, y] = [at % width, (at / width) | 0];
                count++;
                if (x < left) left = x;
                if (x > right) right = x;
                if (y < top) top = y;
                if (y > bottom) bottom = y;
                for (let dy = -1; dy <= 1; dy++) {
                    for (let dx = -1; dx <= 1; dx++) {
                        const [nx, ny] = [x + dx, y + dy];
                        if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                        const next = ny * width + nx;
                        if (marks[next] === kind && !seen[next]) { seen[next] = 1; stack[size++] = next; }
                    }
                }
            }
            const [w, h] = [right - left + 1, bottom - top + 1];
            if (h >= lowest && h <= highest && w <= h * 8 && w >= 2 && count > 8 && count < w * h * 0.8) {
                // In handwriting a whole word is one spot, with much of the ground showing through.
                const letters = w >= h * 2 && count < w * h * 0.45 ? Math.round(w / h * 1.5) : 1;
                spots.push({ left, right, h, middle: (top + bottom) / 2, w, letters, ink: count / (w * h) });
            }
        }
        return spots;
    };

    // Standard deviation as a share of the mean.
    const spread = values => {
        const mean = values.reduce((a, b) => a + b, 0) / values.length;
        return values.length ? Math.sqrt(values.reduce((sum, v) => sum + (v - mean) ** 2, 0) / values.length) / mean : 0;
    };

    // Rows of spots, each about as high as the one before and close to it.
    const linesOf = spots => {
        spots.sort((a, b) => a.left - b.left);
        const taken = new Set();
        const gaps = [];
        let [lines, letters] = [0, 0];
        for (const first of spots) {
            if (taken.has(first)) continue;
            let [last, count] = [first, first.letters];
            const row = [first];
            for (const s of spots) {
                if (s.left <= last.left || taken.has(s)) continue;
                const tall = Math.max(last.h, s.h);
                if (s.left - last.right > tall * 1.1) {
                    if (s.left - last.right > highest * 1.1) break;
                    continue;
                }
                if (s.left < last.right - tall * 0.3 || Math.min(last.h, s.h) < tall * 0.5 || Math.abs(s.middle - last.middle) > tall * 0.4) continue;
                row.push(s);
                last = s;
                count += s.letters;
            }
            if (count >= 4 && last.right - first.left >= first.h * 2) {
                lines++;
                letters += count;
                row.forEach((s, i) => { taken.add(s); if (i) gaps.push(s.left - row[i - 1].left); });
            }
        }
        // Tiles and checked cloth stand in rows, too, but each as wide and as far away as the next. So are the
        // letters on a receipt, only that an M has more ink than an l.
        const uneven = Math.max(spread([...taken].map(s => s.w)), spread(gaps));
        const ink = spread([...taken].map(s => s.ink));
        return { lines, letters, share: taken.size / (spots.length || 1), uneven, ink };
    };

    // Set on photos of pages, textures, food and rooms (docs/adr/0095): a page read at arm's length passes,
    // a table, a cloth or a plate does not. The few words on the front of a package are too few on purpose.
    const isWritten = w => w.lines >= 3 && w.letters >= 25 && w.share >= 0.55
        && (w.uneven >= 0.25 || (w.ink >= 0.1 && w.ink <= 0.25));

    /** What a picture shows: a coarse look to compare with, its brightness, and whether it is a page of writing. */
    window.dao.lookAt = (source, shape = width / height) => {
        const grey = draw(source, shape);
        if (!grey) return null;
        const coarse = new Float32Array(columns * rows);
        for (let i = 0; i < grey.length; i += 3) coarse[(((i / width) | 0) / cell | 0) * columns + ((i % width) / cell | 0)] += grey[i] * 3 / cell ** 2;
        const light = coarse.reduce((a, b) => a + b) / coarse.length;
        const marks = standOut(grey);
        const writing = [1, 2].map(kind => linesOf(spotsOf(marks, kind))).sort((a, b) => b.letters - a.letters)[0];
        return { coarse: coarse.map(v => v - light), light, writing, written: isWritten(writing) };
    };

    /** How far two looks are apart, without the light getting brighter or darker. */
    window.dao.lookDiffers = (a, b) => a.coarse.reduce((sum, v, i) => sum + Math.abs(v - b.coarse[i]), 0) / a.coarse.length;
})();
