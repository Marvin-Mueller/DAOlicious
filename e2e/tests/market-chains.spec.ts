import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Chain chips on the markets page (scripts/e2e.sh seeds two Migros, one Coop and one dm nearby):
// tapping a chain narrows the list, "All" brings everything back. The choice is a cookie
// of this browser, so both profiles can tap through it.

test('Market chains: a chain chip narrows the list and "All" resets it', async ({ page }) => {
  // No map tiles from the internet in tests: an empty answer keeps the map quiet and offline.
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));
  await page.goto('/shopping/markets');
  const chips = page.getByRole('group', { name: 'Ketten' });
  const fold = page.locator('.market-chains summary');
  await expect(fold).toContainText('Alle');
  await fold.click();
  const rows = page.locator('section[aria-labelledby="markets-near-heading"] .market__name');
  await expect(rows).toHaveCount(4);
  await expect(chips.getByRole('button', { name: 'Alle' })).toHaveAttribute('aria-pressed', 'true');
  // Two kinds of shop nearby: the chips are grouped under the kind's name.
  await expect(chips.getByRole('group', { name: 'Supermärkte' }).getByRole('button')).toHaveText(['Migros', 'Coop']);
  await expect(chips.getByRole('group', { name: 'Drogerien' }).getByRole('button')).toHaveText(['dm']);

  await afterPost(page, () => chips.getByRole('button', { name: 'Coop' }).click());
  await expect(rows).toHaveText(['Coop Musterstrasse']);

  // A market is one line; a tap shows the rest.
  const route = page.getByRole('link', { name: 'Weg zu Coop Musterstrasse in der Karten-App' });
  await expect(route).toBeHidden();
  await rows.click();
  await expect(route).toBeVisible();
  await rows.click();
  await expect(route).toBeHidden();

  // The fold stays open between taps and names the choice.
  await expect(fold).toContainText('Coop');
  await expect(chips.getByRole('button', { name: 'Coop' })).toHaveAttribute('aria-pressed', 'true');
  await expect(chips.getByRole('button', { name: 'Alle' })).toHaveAttribute('aria-pressed', 'false');
  // The chips stay in view after the tap.
  await expect(chips).toBeInViewport();
  await expectNoHorizontalScroll(page);

  // The choice survives a new visit on this device.
  await page.goto('/shopping/markets');
  await expect(rows).toHaveCount(1);

  await afterPost(page, () => chips.getByRole('button', { name: 'Migros' }).click());
  await expect(rows).toHaveCount(3);
  await expect(chips.getByRole('button', { name: 'Migros' })).toHaveAttribute('aria-pressed', 'true');

  await afterPost(page, () => chips.getByRole('button', { name: 'Alle' }).click());
  await expect(rows).toHaveCount(4);
  await expect(chips.getByRole('button', { name: 'Alle' })).toHaveAttribute('aria-pressed', 'true');
});
