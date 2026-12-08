import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Kitchen card for eating out (wish 14b, ADR 0033): reached from the "Today for" sheet,
// switch the restaurant's language, show it full screen and close it again. Read-only.
test.skip(({ isMobile }) => !isMobile, 'Phone only: the card is shown on a phone in the restaurant.');

test('The kitchen card opens from "Today for", changes language and goes full screen', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/');
  await page.locator('.audience__chips button[popovertarget="audience-label-guest"]').click();
  const row = page.locator('#audience-label-guest a.audience__out');
  await expect(row).toBeVisible();
  await row.click();

  await expect(page).toHaveURL(/\/auswaerts$/);
  const card = page.locator('#kitchen-card');
  await expect(card).toHaveAttribute('lang', 'de');
  await expect(card.locator('.allergy-card__title')).toHaveText('Bitte beachten');

  await page.locator('.eat__languages a', { hasText: 'Italiano' }).click();
  await expect(page).toHaveURL(/sprache=it/);
  await expect(card).toHaveAttribute('lang', 'it');
  await expect(card.locator('.allergy-card__title')).toHaveText('Per favore, attenzione');
  await expect(page.locator('.eat__languages a[aria-current="true"]')).toContainText('Italiano');
  await expect(page.getByText('Diese Übersetzung ist noch nicht geprüft.')).toBeVisible();
  await expectNoHorizontalScroll(page);

  const full = page.locator('[data-card-full]');
  await expect(full).toBeVisible();
  await full.click();
  await expect(card).toHaveClass(/allergy-card--full/);
  const close = card.locator('[data-card-close]');
  await expect(close).toBeVisible();
  await expect(close).toBeFocused();
  await close.click();
  await expect(card).not.toHaveClass(/allergy-card--full/);
  await expect(close).toBeHidden();
  await expect(full).toBeFocused();

  expect(errors).toEqual([]);
});

test('A person\'s kitchen card opens from their settings page', async ({ page }) => {
  await page.goto('/profile/person/standard');
  await page.locator('a.person-form__card').click();
  await expect(page).toHaveURL(/\/auswaerts\?person=standard$/);
  await expect(page.locator('#kitchen-card')).toBeVisible();
  await expect(page.locator('.audience')).toHaveCount(0);
});
