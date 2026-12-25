import { test, expect, expectNoHorizontalScroll, afterPost, unfoldTrip } from './fixtures';

// Runs against the second household of scripts/e2e.sh, which starts without favourite
// markets (project "handy-fresh"). With the Migros chips chosen on this device, the shopping
// list suggests the nearby Migros markets; "Hier einkaufen" starts the trip there and the
// market joins "Deine Märkte". The test puts the household back at the end, so a retry
// starts from the same empty state.

const market = 'Migros Beispielplatz';

test('Market suggestion: without favourites the chosen chain is suggested and becomes a favourite', { tag: '@ingest' }, async ({ page, context, baseURL }) => {
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));
  await context.addCookies([{ name: 'maerkte-ketten', value: 'migros', url: baseURL! }]);

  await page.goto('/shopping');
  // The first suggestion stands in the top line, "+" below it opens all of them.
  await unfoldTrip(page);
  await page.getByRole('button', { name: 'Andere Märkte' }).click();
  const section = page.locator('#shop-markets');
  await expect(section.getByText('Aus deinen Ketten in der Nähe.')).toBeVisible();
  await expect(section.locator('.market__name')).toHaveText([market, 'Migros Demoweg']);
  await expectNoHorizontalScroll(page);

  // Shop at the first suggestion: the trip starts there and the hint is gone.
  await afterPost(page, () => section.getByRole('button', { name: new RegExp(`einkaufen \\(${market}\\)`) }).click());
  await unfoldTrip(page);
  await expect(page.getByRole('button', { name: 'Ohne Markt' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Andere Märkte' })).toBeVisible();
  await expect(page.getByText('Aus deinen Ketten in der Nähe.')).toHaveCount(0);

  // The market is now one of the household's markets.
  await page.goto('/shopping/markets');
  const unfavourite = page.getByRole('button', { name: `${market} nicht mehr als Lieblingsmarkt` });
  await expect(unfavourite).toBeVisible();

  // Back to the empty state: end the trip, then the market is no favourite any more.
  await page.goto('/shopping');
  const end = page.getByRole('button', { name: 'Ohne Markt' });
  if (await end.count() > 0) {
    await afterPost(page, () => end.click());
  }
  await page.goto('/shopping/markets');
  await afterPost(page, () => page.getByRole('button', { name: `${market} nicht mehr als Lieblingsmarkt` }).click());
  await page.goto('/shopping');
  await unfoldTrip(page);
  await page.getByRole('button', { name: 'Andere Märkte' }).click();
  await expect(page.getByText('Aus deinen Ketten in der Nähe.')).toBeVisible();
});
