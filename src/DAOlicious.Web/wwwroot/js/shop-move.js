// The item sheet on the shopping list (Components/UI/ShopMoveAisle.razor): the small button
// next to a line opens the one shared sheet; this fills in which line it is about, marks the
// department the line sits in now and puts in the household's product for it. Delegated, so it survives enhanced re-renders.
//
// Those buttons show only while the list is being adjusted ("⋯" > "Artikel anpassen" until "Fertig",
// css/shop-move.css), so the list in the shop is just the items. The state lives in the page: a
// patch after a save keeps it, leaving the list or a reload ends it.
(() => {
    let editing = false;
    const showEditing = () => document.documentElement.toggleAttribute('data-shop-edit', editing);
    document.addEventListener('click', e => {
        const toggle = e.target.closest?.('button[data-shop-edit]');
        if (!toggle) return;
        editing = toggle.dataset.shopEdit === 'on';
        showEditing();
        // The pressed button is gone with the mode: go on at its counterpart, after "⋯" has closed
        // and given the focus back to its own, by then hidden, button.
        requestAnimationFrame(() => document.querySelector(editing
            ? '.shop-edit__done' : '.page-header__tools > [popovertarget="shop-more"]')?.focus());
    });
    window.addEventListener('load', () => window.Blazor?.addEventListener('enhancedload', () => {
        // Nothing left to adjust (or another page): the way out of the mode is gone with it.
        editing &&= !!document.querySelector('.shop-edit__done');
        showEditing();
    }));

    document.addEventListener('click', e => {
        const opener = e.target.closest?.('[data-move-key]');
        const sheet = opener ? document.getElementById(opener.getAttribute('popovertarget')) : null;
        if (!sheet) return;

        sheet.querySelectorAll('input[data-move-key]').forEach(key => { key.value = opener.dataset.moveKey; });
        const title = sheet.querySelector('[data-move-title]');
        if (title) title.textContent = title.dataset.moveTitle.replace('{0}', opener.dataset.moveName ?? '');
        const remove = sheet.querySelector('[data-move-remove]');
        if (remove) {
            remove.hidden = opener.dataset.moveOwn === undefined;
            remove.value = opener.dataset.moveKey;
        }
        const current = opener.dataset.moveDepartment || 'other';
        sheet.querySelectorAll('[data-department]').forEach(option => {
            const here = option.dataset.department === current;
            if (here) option.setAttribute('aria-current', 'true');
            else option.removeAttribute('aria-current');
        });

        // "Our product" (ShopItemProduct): the line's name and the product it shows now, with
        // its market; without one the field is empty and the trip's market stays preselected.
        sheet.querySelectorAll('[data-move-name-field]').forEach(name => { name.value = opener.dataset.moveName ?? ''; });
        sheet.querySelectorAll('[data-move-department-field]').forEach(d => { d.value = opener.dataset.moveDepartment ?? ''; });
        // The aisle at the trip's market (ShopItemAisle, ADR 0079): what is written down now.
        sheet.querySelectorAll('[data-aisle-field]').forEach(f => { f.value = opener.dataset.moveAisle ?? ''; });
        // "Immer im Haus" (ShopItemStaple, 47b): on when the line's key is one of the staples.
        const staple = sheet.querySelector('[data-staple-field]');
        if (staple) staple.checked = (staple.form?.dataset.stapleKeys ?? '').split('|').includes(opener.dataset.moveKey);
        const product = sheet.querySelector('[data-product-field]');
        if (product) product.value = opener.dataset.product ?? '';
        const market = sheet.querySelector('[data-product-market-field]');
        if (market) {
            if (market.dataset.initial === undefined) market.dataset.initial = market.value;
            const where = opener.dataset.product ? (opener.dataset.productMarket ?? '') : null;
            const option = where === null ? null
                : where === '' ? market.querySelector('option[value=""]')
                : [...market.options].find(o => o.dataset.marketName === where);
            // Without a product, the market the line is bought at (48b) comes first, else the trip's.
            const line = opener.dataset.moveMarket ? market.querySelector(`option[value="${CSS.escape(opener.dataset.moveMarket)}"]`) : null;
            market.value = option ? option.value : (line ? line.value : market.dataset.initial);
        }

        // "Wo kaufen?" (ShopLineMarket, 48b): the line's market is pressed ("" = anywhere);
        // "Immer dort kaufen" only when the item has a product whose market it can change, and
        // only online: a move made offline waits on the device (js/offline.js), the product does not.
        const where = opener.dataset.moveMarket ?? '';
        sheet.querySelectorAll('[data-line-market]').forEach(chip => {
            chip.setAttribute('aria-pressed', chip.dataset.lineMarket === where ? 'true' : 'false');
        });
        const always = sheet.querySelector('[data-line-market-always]');
        if (always) {
            always.hidden = !opener.dataset.product || !navigator.onLine;
            always.querySelector('input').checked = false;
        }

        // A department remembered for this item: name it and offer to forget it.
        const forget = sheet.querySelector('[data-move-forget]');
        const remembered = opener.dataset.moveRemembered;
        const label = remembered ? sheet.querySelector(`[data-department="${CSS.escape(remembered)}"] span`) : null;
        if (forget) {
            forget.hidden = !label;
            const hint = forget.querySelector('[data-move-remembered]');
            if (hint && label) hint.textContent = hint.dataset.moveRemembered.replace('{0}', label.textContent);
        }
    });
})();
