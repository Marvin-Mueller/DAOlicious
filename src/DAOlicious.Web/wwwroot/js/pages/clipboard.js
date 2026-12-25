// The clipboard as a source of recipes (ADR 0095). Safari and Firefox let a page read it only after a
// tap and ask each time ("Einfügen", js/pages/scan-any.js). A browser that has granted reading for good
// (Chrome) is asked without a tap: then a copied recipe shows by itself (js/pages/paste-preview.js).
(() => {
    let taken = null; // the words last handed out: not offered again

    // { files, text }; throws when the person or the browser refused.
    // A picture wins over the text beside it: a copied photo often brings its address along.
    const read = async () => {
        if (!navigator.clipboard.read) return { files: [], text: (await navigator.clipboard.readText()).trim() };
        const items = await navigator.clipboard.read();
        const files = await Promise.all(items.flatMap(item => {
            const type = item.types.find(t => t.startsWith('image/'));
            return type ? [item.getType(type).then(blob => new File([blob], 'clipboard', { type }))] : [];
        }));
        for (const type of ['text/plain', 'text/uri-list']) {
            const item = items.find(i => i.types.includes(type));
            const text = item ? (await (await item.getType(type)).text()).trim() : '';
            if (text) return { files, text };
        }
        return { files, text: '' };
    };

    // Unasked, only what is plainly a recipe counts: anything may have been copied last, and a
    // link shown is a link the server looks at.
    const amounts = /\d\s*(g|kg|ml|cl|dl|l|el|tl|prisen?|bund|stück|tbsp|tsp|cups?|oz|cda|cdta)\b/gi;
    const looksLikeRecipe = text => {
        if (/^https?:\/\/\S+$/i.test(text)) return /rezept|recipe|receta|recette|ricett/i.test(text);
        return text.includes('\n') && (text.match(amounts)?.length ?? 0) >= 3;
    };

    window.dao.readClipboard = async () => {
        const content = await read();
        taken = content.text || taken;
        return content;
    };

    /** The words of a copied recipe, or null; never asks the person. */
    window.dao.copiedRecipe = async () => {
        try {
            if ((await navigator.permissions.query({ name: 'clipboard-read' })).state !== 'granted') return null;
            const { text } = await read();
            if (text === taken || !looksLikeRecipe(text)) return null;
            taken = text;
            return text;
        } catch {
            return null; // Safari and Firefox know no such permission; or the window has no focus
        }
    };
})();
