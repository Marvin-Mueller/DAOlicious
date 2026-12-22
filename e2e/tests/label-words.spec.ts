import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Label words under the kitchen card (docs/features/travel-packs.md): pick the card language, open
// "Auf Etiketten im Laden" and see the words packs print, with the gloss for histamine
// categories. Read-only.
test.skip(({ isMobile }) => !isMobile, 'Phone only: the words are read in the shop.');

test('Label words open under the kitchen card in the card language', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/eating-out?language=it');
  const block = page.locator('details.label-words');
  await expect(block).toBeVisible();
  await expect(block).not.toHaveAttribute('open', '');
  const summary = block.locator('summary');
  await expect(summary).toContainText('Italiano');

  await summary.click();
  await expect(block).toHaveAttribute('open', '');
  const aged = block.locator('.word-tag', { hasText: 'stagionato' });
  await expect(aged).toBeVisible();
  await expect(aged.locator('[lang="it"]')).toHaveText('stagionato');
  await expect(aged.locator('.word-tag__gloss')).toHaveText('gereift');
  await expect(block.getByText('Diese Wörter sind noch nicht geprüft.')).toBeVisible();
  await expectNoHorizontalScroll(page);

  await page.locator('.eat__languages').getByRole('button', { name: 'Français' }).click();
  await expect(page).toHaveURL(/language=fr/);
  await expect(page.locator('details.label-words summary')).toContainText('Français');

  expect(errors).toEqual([]);
});
