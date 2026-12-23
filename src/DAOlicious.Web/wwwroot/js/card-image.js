// Kitchen card as an image (·): "Share as image" in the card's share sheet draws the
// card ([data-card-image] names its element) on a canvas and hands the PNG to the system
// share sheet (WhatsApp, Photos, ...) or, where the browser cannot share files, saves it.
// The image is drawn as soon as the sheet opens, so the tap itself shares right away: some
// browsers (Safari) refuse a share that comes after waiting. Hidden without canvas support.
// Delegated, so it survives Blazor's enhanced navigation.
(() => {
    const WIDTH = 1080;
    const PAD = 72;
    const STYLES = {
        title: { size: 64, weight: 700, gap: 28, line: 1.2 },
        heading: { size: 40, weight: 700, gap: 16, line: 1.3, before: 28 },
        person: { size: 34, weight: 700, gap: 10, line: 1.3, before: 16, muted: true },
        text: { size: 38, weight: 400, gap: 20, line: 1.4 },
        item: { size: 40, weight: 400, gap: 12, line: 1.35, indent: 44 },
        traces: { size: 40, weight: 700, gap: 12, line: 1.35, before: -12, indent: 44 },
        thanks: { size: 40, weight: 600, gap: 12, line: 1.3, before: 16 },
        note: { size: 30, weight: 400, gap: 0, line: 1.4, before: 16, muted: true },
    };

    const canDraw = () => {
        const canvas = document.createElement('canvas');
        return typeof canvas.getContext === 'function' && typeof canvas.toBlob === 'function' && typeof File === 'function';
    };

    const reveal = () => {
        if (!canDraw()) return;
        document.querySelectorAll('[data-card-image][hidden]').forEach(el => el.hidden = false);
    };

    // The card's visible text in reading order: title, intro, headings with their lines,
    // thanks and the note. The close button of the full-screen mode is not part of it.
    // The folded questions count as opened: their summary is a heading, the list follows.
    const blocks = card => [...card.children].filter(el => !el.hidden && !el.matches('button')).flatMap(el => {
        if (el.tagName === 'DETAILS') return blocks(el);
        if (el.tagName === 'SUMMARY') return [{ kind: 'heading', text: el.textContent.trim() }];
        if (el.tagName === 'UL') return [...el.children].flatMap(li => {
            const traces = li.querySelector('.allergy-card__traces')?.textContent.trim() ?? '';
            const text = li.textContent.trim();
            return [
                { kind: 'item', text: text.slice(0, text.length - traces.length).trim() },
                { kind: 'traces', text: traces },
            ];
        });
        const kind = el.tagName === 'H2' ? 'title'
            : el.tagName === 'H3' ? 'heading'
            : el.tagName === 'H4' ? 'person'
            : el.classList.contains('allergy-card__note') ? 'note'
            : el.classList.contains('allergy-card__thanks') ? 'thanks' : 'text';
        return [{ kind, text: el.textContent.trim() }];
    }).filter(b => b.text.length > 0);

    const wrap = (ctx, text, width) => {
        const lines = [];
        let line = '';
        // A lone French "?" or ":" never starts a line: it stays with the word before it.
        const words = text.split(/\s+/).reduce((all, word) => {
            if (all.length > 0 && /^[?!:;»]+$/.test(word)) all[all.length - 1] += ` ${word}`; else all.push(word);
            return all;
        }, []);
        for (const word of words) {
            const next = line ? `${line} ${word}` : word;
            if (line && ctx.measureText(next).width > width) { lines.push(line); line = word; } else { line = next; }
        }
        if (line) lines.push(line);
        return lines;
    };

    // Two passes over the same layout: measure the height, then draw on a canvas that fits.
    const layout = (ctx, items, fonts, draw) => {
        let y = PAD;
        for (const b of items) {
            const s = STYLES[b.kind];
            const indent = s.indent ?? 0;
            y += s.before ?? 0;
            ctx.font = `${s.weight} ${s.size}px ${b.kind === 'title' || b.kind === 'heading' ? fonts.head : fonts.body}`;
            const lines = wrap(ctx, b.text, WIDTH - 2 * PAD - indent);
            lines.forEach((text, i) => {
                const base = y + s.size;
                if (draw) {
                    ctx.globalAlpha = s.muted ? 0.72 : 1;
                    if (b.kind === 'item' && i === 0) {
                        ctx.fillStyle = fonts.accent;
                        ctx.beginPath();
                        ctx.arc(PAD + 12, base - s.size * 0.32, 7, 0, 2 * Math.PI);
                        ctx.fill();
                        ctx.fillStyle = fonts.color;
                    }
                    ctx.fillText(text, PAD + indent, base);
                }
                y += s.size * s.line;
            });
            y += s.gap;
        }
        return y + PAD;
    };

    const render = card => new Promise(resolve => {
        const look = getComputedStyle(card);
        const head = card.querySelector('h2') ?? card;
        const accent = getComputedStyle(document.documentElement).getPropertyValue('--accent').trim() || look.color;
        const transparent = look.backgroundColor === 'rgba(0, 0, 0, 0)' || look.backgroundColor === 'transparent';
        const fonts = {
            body: look.fontFamily,
            head: getComputedStyle(head).fontFamily,
            color: look.color,
            accent,
            background: transparent ? getComputedStyle(document.body).backgroundColor : look.backgroundColor,
        };
        const items = blocks(card);
        const canvas = document.createElement('canvas');
        const ctx = canvas.getContext('2d');
        if (!ctx) { resolve(null); return; }
        canvas.width = WIDTH;
        canvas.height = Math.ceil(layout(ctx, items, fonts, false));
        ctx.fillStyle = fonts.background;
        ctx.fillRect(0, 0, canvas.width, canvas.height);
        ctx.fillStyle = fonts.color;
        ctx.textBaseline = 'alphabetic';
        layout(ctx, items, fonts, true);
        canvas.toBlob(blob => resolve(blob), 'image/png');
    });

    const prepared = new WeakMap();

    const prepare = button => {
        const card = document.getElementById(button.dataset.cardImage);
        if (!card) return Promise.resolve(null);
        const name = button.dataset.fileName || 'kitchen-card.png';
        const file = render(card).then(blob => blob ? new File([blob], name, { type: 'image/png' }) : null);
        prepared.set(button, file);
        return file;
    };

    const save = file => {
        const url = URL.createObjectURL(file);
        const link = document.createElement('a');
        link.href = url;
        link.download = file.name;
        document.body.append(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 10_000);
    };

    // Opening the sheet draws the image ahead of the tap.
    document.addEventListener('toggle', e => {
        if (e.newState !== 'open' || !(e.target instanceof Element)) return;
        e.target.querySelectorAll('[data-card-image]').forEach(button => { prepare(button); });
    }, true);

    document.addEventListener('click', async e => {
        const button = e.target instanceof Element ? e.target.closest('[data-card-image]') : null;
        if (!button) return;
        const file = await (prepared.get(button) ?? prepare(button));
        if (!file) return;
        const box = button.closest('[data-share-from]');
        if (typeof navigator.canShare === 'function' && navigator.canShare({ files: [file] })) {
            try {
                await navigator.share({ files: [file], title: box?.dataset.shareTitle });
            } catch {
                // Cancelled by the person or refused by the browser: nothing to report.
            }
            return;
        }
        save(file);
    });

    document.addEventListener('DOMContentLoaded', reveal);
    window.Blazor?.addEventListener('enhancedload', reveal);
    reveal();
})();
