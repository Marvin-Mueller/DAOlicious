import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "From the web" (docs/features/discover.md): scripts/e2e.sh leaves three names in the fresh household.
// The two that could be tapped do not exist, and the third one's picture is answered here with something
// that is none: no portal is asked.
test('Aus dem Netz: a searched dish is one tap away', { tag: '@ingest' }, async ({ page }) => {
  await page.route('https://recipecontent.fooby.ch/**', route =>
    route.fulfill({ contentType: 'image/jpeg', body: 'no picture' }));
  await page.goto('/recipes?q=Paella');
  const shelf = page.getByTestId('web-recipes');
  await expect(shelf.getByRole('heading', { name: 'Aus dem Netz' })).toBeVisible();
  const cards = shelf.getByRole('button');
  await expect(cards).toHaveCount(3);
  await expectNoHorizontalScroll(page);

  // A picture that cannot be loaded leaves the first letter, never a broken image.
  const broken = cards.filter({ hasText: 'Paella mit Kartoffeln' });
  await broken.scrollIntoViewIfNeeded();
  await expect(broken.locator('img')).toBeHidden();
  await expect(broken.getByText('P', { exact: true })).toBeVisible();

  await cards.nth(1).click();

  await expect(page).toHaveURL(/\/import\/status\//);
  // The way to try again carries the address of the tapped card, not of its neighbour.
  await expect(page.getByRole('link', { name: 'Nochmals versuchen' }))
    .toHaveAttribute('href', `/import?url=${encodeURIComponent('https://portal.invalid/rezept/paella-mit-linsen')}`, { timeout: 30_000 });
});
