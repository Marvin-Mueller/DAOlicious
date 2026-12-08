import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Menu photo (wish 14c, ADR 0033): the "Speisekarte" half of /auswaerts with the made-up
// menu from e2e/fixtures/menus.json (no vision call in tests). Dishes are never "fine":
// only "Eher nicht" or "Nachfragen", with the reason in one line and more on tap.
test.skip(({ isMobile }) => !isMobile, 'Phone only: menus are photographed in the restaurant.');

test('The menu half shows each dish with its estimate, the why on tap, and delete with undo', async ({ page }) => {
  await page.goto('/auswaerts');
  await page.locator('.eat__tabs a', { hasText: 'Speisekarte' }).click();
  await expect(page).toHaveURL(/\/auswaerts\/speisekarte$/);
  await expect(page.locator('.eat__tabs a[aria-current="page"]')).toHaveText('Speisekarte');

  const dishes = page.locator('.menu-dish');
  await expect(dishes).toHaveCount(4);
  for (const badge of await dishes.locator('.verdict').allTextContents()) {
    expect(['Eher nicht', 'Nachfragen']).toContain(badge.trim());
  }

  // Spaghetti: the tomato the menu names is load-bearing for histamine.
  const spaghetti = dishes.filter({ hasText: 'Spaghetti al pomodoro' });
  await expect(spaghetti.locator('.verdict')).toHaveText('Eher nicht');
  await expect(spaghetti.locator('.menu-dish__line')).toHaveText('Wegen Tomate.');

  // Risotto: nothing flagged for this party, still only "ask"; what kitchens add shows on tap.
  const risotto = dishes.filter({ hasText: 'Risotto ai funghi porcini' });
  await expect(risotto.locator('.verdict')).toHaveText('Nachfragen');
  await expect(risotto.locator('.menu-dish__line')).toHaveText('Frag, wie es gemacht wird.');
  await risotto.locator('summary').click();
  await expect(risotto.locator('details')).toHaveAttribute('open', '');
  await expect(risotto.getByText('Auf der Karte: funghi porcini und prezzemolo.')).toBeVisible();
  await expect(risotto.getByText(/Oft auch drin: .*Parmesan/)).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Delete and undo: the menu goes, a toast offers it back, undo shows it again.
  await page.locator('.menu-saved form button[aria-label="Speisekarte löschen"]').click();
  await expect(page).toHaveURL(/geloescht=demo-menu/);
  await expect(page.locator('.menu-dish')).toHaveCount(0);
  await expect(page.getByText('Noch keine Speisekarte')).toBeVisible();
  await page.locator('.notice--toast button', { hasText: 'Rückgängig' }).click();
  await expect(page).toHaveURL(/karte=demo-menu/);
  await expect(page.locator('.menu-dish')).toHaveCount(4);
});
