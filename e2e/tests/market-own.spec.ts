import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Own shops (wish 48f): a shop the chain search does not find is added by name and address,
// or placed with a tap on the map, and becomes one of the household's markets. Removing it
// asks once. The name carries the project, so phone and desktop do not meet in the shared
// demo household, and the test removes its shop again at the end.

test('Own shop: add by name, place from the map, remove with one confirm', async ({ page }, info) => {
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 204 }));
  const name = `Asia-Laden Test ${info.project.name}`;
  await page.goto('/shopping/markets');

  const sheet = page.locator('#market-own-sheet');
  await page.getByRole('button', { name: 'Eigenen Laden hinzufügen' }).click();
  await expect(sheet).toBeVisible();
  await expect(sheet.getByText('Ohne Ort auf der Karte sucht „Weg“ nach der Adresse.')).toBeVisible();
  await sheet.getByLabel('Name').fill(name);
  await sheet.getByLabel('Adresse (freiwillig)').fill('Bahnhofplatz 3');
  await sheet.getByText('Bioladen').click();
  await expect(sheet.getByRole('radio', { name: 'Bioladen' })).toBeChecked();
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => sheet.getByRole('button', { name: 'Laden hinzufügen' }).click());

  // The shop is one of "Deine Märkte", marked as own, its row in view.
  const favourites = page.locator('section[aria-labelledby="markets-fav-heading"]');
  const row = favourites.locator('.market', { hasText: name });
  await expect(row).toBeVisible();
  await expect(row.locator('.market__meta')).toHaveText('Eigener Laden · Bahnhofplatz 3');
  await expect(row).toBeInViewport();
  await expect(sheet).toBeHidden();

  // A tap on the map offers an own shop right there; it opens the sheet with the place set.
  const map = page.locator('.market-map__canvas');
  await map.scrollIntoViewIfNeeded();
  await map.click({ position: { x: 60, y: 60 } });
  await page.getByRole('button', { name: 'Eigenen Laden hier hinzufügen' }).click();
  await expect(sheet).toBeVisible();
  await expect(sheet.getByText('Ort von der Karte übernommen')).toBeVisible();
  await expect(sheet.locator('input[name="lat"]')).not.toHaveValue('');
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  await expect(sheet).toBeHidden();

  // Removing asks once.
  const bin = row.locator(`summary[aria-label="${name} entfernen"]`);
  await bin.click();
  await expect(row.getByRole('button', { name: 'Laden entfernen' })).toBeVisible();
  await afterPost(page, () => row.getByRole('button', { name: 'Laden entfernen' }).click());
  await expect(favourites.locator('.market', { hasText: name })).toHaveCount(0);
});
