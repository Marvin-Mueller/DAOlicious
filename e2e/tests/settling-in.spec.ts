import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// A new household settles in (ADR 0099). It has an app of its own (scripts/e2e.sh) that no other
// spec opens, because "Show everything" cannot be taken back.
test.use({ baseURL: process.env.E2E_NEW_URL ?? 'http://localhost:5244' });

test('A new household starts with the core, and one tap shows everything', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one household, so on the phone only');
  const tabs = page.locator('nav.tabbar .nav-item');

  await page.goto('/');
  await expect(tabs).toHaveText(['Heute', 'Rezepte', 'Einkauf']);
  const setup = page.locator('.setup-hint');
  await setup.locator('#setup-name').fill('Kim');
  await afterPost(page, () => setup.getByRole('button', { name: 'Los geht’s' }).click());
  await expect(setup).toHaveCount(0);
  await expect(tabs).toHaveText(['Heute', 'Rezepte', 'Einkauf']);

  // The allergy card protects, so it never waits; the diary does.
  await expect(page.locator('[data-tour="nav-eating-out"]')).toBeVisible();
  await expect(page.locator('[data-tour="nav-diary"]')).toHaveCount(0);

  // The shopping page asks for no market and has no empty "At home"; "⋯" reaches both.
  await page.goto('/shopping');
  await expect(page.locator('[data-tour="shop-views"], [data-tour="shop-markets"]')).toHaveCount(0);
  await page.locator('.page-header').getByRole('button', { name: 'Mehr' }).click();
  await expect(page.locator('#shop-more li')).toHaveText(['Zu Hause', 'Märkte']);

  await page.goto('/');
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => page.getByRole('button', { name: 'Alles zeigen' }).click());
  await expect(tabs).toHaveText(['Heute', 'Rezepte', 'Woche', 'Einkauf']);
  await expect(page.locator('[data-tour="nav-diary"]')).toBeVisible();
  await expect(page.getByTestId('show-everything')).toHaveCount(0);
});
