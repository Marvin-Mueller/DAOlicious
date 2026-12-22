import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Receipt photo or PDF: a digital receipt PDF (with a text layer, as the
// chains' apps send it) is chosen on the receipt page, read in the background without Claude,
// and lands on the same check form as pasted text. Runs in the second household of
// scripts/e2e.sh (project "handy-fresh"), so the list is not shared with
// shopping-receipt.spec.ts. It ticks its line off first, like
// after a trip: a receipt is matched to the ticked-off lines only, and scanner-tick.fresh.spec.ts
// leaves (or, running in parallel, has) a ticked-off line in this household, which would
// otherwise be the only line the receipt is matched to.

/** A minimal one-page PDF with a text layer (Helvetica). */
function textPdf(lines: string[]): Buffer {
  const ops = ['BT', '/F1 10 Tf', '12 TL', '20 800 Td', ...lines.map(l => `(${l}) Tj T*`), 'ET'].join('\n');
  const objects = [
    '<< /Type /Catalog /Pages 2 0 R >>',
    '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
    '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 300 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>',
    '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
    `<< /Length ${ops.length} >>\nstream\n${ops}\nendstream`,
  ];
  let out = '%PDF-1.4\n';
  const offsets: number[] = [];
  objects.forEach((body, i) => {
    offsets.push(out.length);
    out += `${i + 1} 0 obj\n${body}\nendobj\n`;
  });
  const xref = out.length;
  out += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`;
  out += offsets.map(o => `${String(o).padStart(10, '0')} 00000 n \n`).join('');
  out += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xref}\n%%EOF\n`;
  return Buffer.from(out, 'latin1');
}

test('Receipt: a PDF from the shop app is read and checked like pasted text', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  // Letters only: digits in the name would read as a quantity on the receipt line.
  const item = `Belegdatei ${Date.now().toString().replace(/\d/g, d => 'abcdefghij'[Number(d)])}`;
  await page.goto('/shopping');
  await page.locator('#shop-add-name').fill(item);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
  const line = page.locator('.shop-item', { hasText: item });
  await afterPost(page, () => line.tap());
  await expect(line).toHaveAttribute('aria-pressed', 'true');

  await page.goto('/shopping/receipt');
  await expectNoHorizontalScroll(page);
  // Choosing the file sends the form (like the photo import); then the page waits for reading.
  await page.locator('form[action="/shopping/receipt/file"] input[type=file]').setInputFiles({
    name: 'beleg.pdf',
    mimeType: 'application/pdf',
    buffer: textPdf(['COOP', `${item} Bio   3.10 A`, 'Total CHF   3.10']),
  });

  await expect(page.getByText(/1 Zeile gelesen, 1 passen zu deiner Liste\./)).toBeVisible({ timeout: 45_000 });
  await expect(page.getByRole('textbox', { name: item })).toHaveValue(/^3[.,]10$/);
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => page.getByRole('button', { name: 'Preise speichern' }).tap());
  await expect(page.getByRole('status').filter({ hasText: /1 Preis gespeichert/ })).toBeVisible();

  // No clean-up with "remove ticked-off lines": that removes every ticked-off line of the
  // household, including the one scanner-tick.fresh.spec.ts has just ticked off while running
  // in parallel (it then cannot find its line again). Our line has a unique name and stays
  // ticked off in the collapsed "done" part, where it matches no other spec.

  expect(errors).toEqual([]);
});
