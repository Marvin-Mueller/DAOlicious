import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Scan into the pantry (wish 20c, docs/features/pantry.md item 3): the scan answer puts a product bought
// without a list line straight into "Zu Hause", says so in the open sheet and links there.
// The answer is opened by address, so no lookup (and no Open Food Facts refresh) runs.
// Shared pantry, so phone run only; the test uses the item up again at the end.

test('Scan into the pantry: put away from the answer, shows at home', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared pantry state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/shopping?scan=2000000000022');
  const sheet = page.locator('#scan');
  await expect(sheet.getByRole('heading', { name: 'Reis-Kartoffel-Pfanne Demo' })).toBeVisible();

  await afterPost(page, () => sheet.getByRole('button', { name: 'Zu Hause einräumen' }).click());

  // The sheet stays open on the same answer and confirms it.
  await expect(sheet).toBeVisible();
  await expect(page).toHaveURL(/scan=2000000000022&eingeraeumt=1/);
  await expect(sheet.getByRole('status')).toContainText('Ist jetzt zu Hause eingeräumt.');
  await expectNoHorizontalScroll(page);

  await sheet.getByRole('link', { name: 'Zu Hause ansehen' }).click();
  await expect(page).toHaveURL(/\/shopping\/pantry$/);
  const row = page.getByRole('button', { name: 'Reis-Kartoffel-Pfanne Demo: Menge, geöffnet, aufgebraucht' });
  // The package size becomes the amount (250 g, more if an earlier run left one behind).
  await expect(row).toContainText(/\d+ g/);
  await expect(row).toContainText('seit heute');

  await row.click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
  await expect(row).toHaveCount(0);
  expect(errors).toEqual([]);
});
