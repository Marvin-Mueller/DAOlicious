// The question about redeemed export slips follows the shop and the day chosen in the receipt check
// (ReceiptSlips.razor): only older slips of that shop can have been redeemed with the receipt.
// What is hidden is disabled too, so it is never sent.
(() => {
    function show(form) {
        const shop = form?.querySelector('[name="market"]')?.value;
        const day = form?.querySelector('[name="date"]')?.value;
        for (const group of form?.querySelectorAll('[data-slips-of]') ?? []) {
            let any = false;
            for (const slip of group.querySelectorAll('[data-slip-day]')) {
                const fits = !!day && slip.dataset.slipDay < day;
                slip.hidden = !fits;
                slip.querySelector('input').disabled = !fits;
                any ||= fits;
            }
            group.hidden = group.disabled = !any || group.dataset.slipsOf !== shop;
        }
    }

    document.addEventListener('change', e => {
        if (e.target instanceof Element && e.target.matches('.receipt-check [name="market"], .receipt-check [name="date"]')) show(e.target.form);
    });
    // The script comes late: the shop may have been changed before it was there.
    document.querySelectorAll('.receipt-check').forEach(show);
})();
