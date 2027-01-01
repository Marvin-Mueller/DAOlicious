import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Menu photo (ADR 0033): a kept menu under /eating-out/restaurants, the made-up
// menu from e2e/fixtures/menus.json (no vision call in tests). Dishes are never "fine":
// only "Eher nicht" or "Nachfragen", with the reason in one line and more on tap.
test.skip(({ isMobile }) => !isMobile, 'Phone only: menus are photographed in the restaurant.');

test('A kept menu shows each dish with its estimate, the why on tap, and delete with undo', async ({ page }) => {
  await page.goto('/eating-out');
  await page.locator('.eat__tabs a', { hasText: 'Restaurants' }).click();
  const kept = page.locator('.menu-saved a[href$="menu=demo-menu"]');
  await expect(kept).toBeHidden();
  await page.locator('[data-tour="menu-recent"] summary').click();
  await expectNoHorizontalScroll(page);
  await kept.click();
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Speisekarte');

  const dishes = page.locator('.menu-dish');
  await expect(dishes).toHaveCount(4);
  for (const badge of await dishes.locator('.verdict').allTextContents()) {
    expect(['Eher nicht', 'Nachfragen']).toContain(badge.trim());
  }

  // Spaghetti: the tomato the menu names is load-bearing for histamine.
  const spaghetti = dishes.filter({ hasText: 'Spaghetti al pomodoro' });
  await expect(spaghetti.locator('.verdict')).toHaveText('Eher nicht');
  await expect(spaghetti.locator('.menu-dish__line')).toHaveText('Wegen Tomate.');
  // Questions per dish: the load-bearing tomato cannot be left out, so the app
  // asks nothing about it (central domain rule); no question box for this party.
  await spaghetti.locator('summary').click();
  await expect(spaghetti.locator('details')).toHaveAttribute('open', '');
  await expect(spaghetti.locator('.menu-questions')).toHaveCount(0);

  // Panna cotta: the cream carries the dish; it can be swapped (lactose-free) but never left
  // out, so never a "without" question: the likely milk by name first. Whether the general
  // question follows depends on whether the swap works for the party (other phone specs edit
  // the shared demo person in parallel, e.g. a milk allergy makes the cream load-bearing), so
  // the rest of the list is checked by unit tests (DishQuestionsTests), not here.
  const pannaCotta = dishes.filter({ hasText: 'Panna cotta' });
  await pannaCotta.locator('summary').click();
  const questions = pannaCotta.locator('.menu-questions__list');
  await expect(questions).toHaveAttribute('lang', 'it');
  await expect(questions.locator('li').first()).toHaveText('Contiene latte?');
  await expect(questions).not.toContainText('senza panna');
  await expect(pannaCotta.locator('.menu-questions')).toContainText('noch nicht geprüft');

  // Risotto: the cream that finishes it is replaceable and can be left out, so it is asked
  // "without" in the menu's own word; what kitchens add shows on tap.
  const risotto = dishes.filter({ hasText: 'Risotto ai funghi porcini' });
  await expect(risotto.locator('.verdict')).toHaveText('Nachfragen');
  await expect(risotto.locator('.menu-dish__line')).toHaveText('Wegen Rahm.');
  await risotto.locator('summary').click();
  await expect(risotto.locator('details')).toHaveAttribute('open', '');
  await expect(risotto.getByText('Auf der Karte: funghi porcini, prezzemolo und panna.')).toBeVisible();
  await expect(risotto.getByText(/Oft auch drin: .*Parmesan/)).toBeVisible();
  await expect(risotto.locator('.menu-questions__list li').first()).toHaveText('Si può preparare senza panna?');
  await expectNoHorizontalScroll(page);

  // Delete and undo: the menu goes, a toast offers it back, undo shows it again.
  await page.getByRole('link', { name: 'Restaurants' }).click();
  const row = page.locator('.menu-saved', { has: page.locator('a[href$="menu=demo-menu"]') });
  await row.getByRole('button', { name: 'Speisekarte löschen' }).click();
  await expect(page).toHaveURL(/deleted-menu=demo-menu/);
  await expect(kept).toHaveCount(0);
  await page.locator('.notice--toast button', { hasText: 'Rückgängig' }).click();
  await expect(page).toHaveURL(/menu=demo-menu/);
  await expect(page.locator('.menu-dish')).toHaveCount(4);
});

test('A read menu is checked, a dish left out and a line fixed, then every dish is estimated', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await page.goto('/eating-out/menu/draft/0000000000000000000000000000014c');
  await expect(page.locator('h1')).toHaveText('Gerichte prüfen');
  await expect(page.locator('#menu-language')).toHaveValue('it');

  // Leave out the salad and add the vanilla the menu did not name to the panna cotta.
  await page.locator('label[for="dish-remove-2"]').click();
  await expect(page.locator('#dish-remove-2')).toBeChecked();
  await page.locator('#dish-lines-3').fill('Rahm\nBeeren\nVanille');
  await expectNoHorizontalScroll(page);
  await page.getByRole('button', { name: 'Gerichte einschätzen' }).click();

  // The rating job runs the ingest (demo excerpt), then the menu shows with three dishes.
  await expect(page).toHaveURL(/\/eating-out\/menu\?draft=0000000000000000000000000000014c/, { timeout: 60_000 });
  const dishes = page.locator('.menu-dish');
  await expect(dishes).toHaveCount(3);
  await expect(dishes.filter({ hasText: 'Insalata verde' })).toHaveCount(0);
  await dishes.filter({ hasText: 'Panna cotta' }).locator('summary').click();
  await expect(dishes.filter({ hasText: 'Panna cotta' }).getByText(/Auf der Karte: .*Vanille/)).toBeVisible();
});

test('A read menu that was left on the status page waits with the restaurants and opens its check', async ({ page }) => {
  await page.goto('/eating-out/restaurants');
  const pending = page.getByTestId('menu-pending');
  await expect(pending.getByRole('heading')).toHaveText('Noch nicht fertig');
  const left = pending.locator('a[href$="/draft/0000000000000000000000000000014d"]');
  await expect(left).toContainText('Risotto ai funghi porcini und Spaghetti al pomodoro');
  await expect(left).toContainText('Gelesen, noch zu prüfen');
  await expectNoHorizontalScroll(page);

  await left.click();
  await expect(page).toHaveURL(/\/eating-out\/menu\/draft\/0000000000000000000000000000014d$/);
  await expect(page.locator('h1')).toHaveText('Gerichte prüfen');
});
