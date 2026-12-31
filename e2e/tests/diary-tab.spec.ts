import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The diary and eating out live on the start page "Today" (docs/plans/simpler-structure.md):
// four tabs, both one tap below the first, and neither is a row in Settings.

test('Today: diary and eating out open from the start page and keep its tab active', async ({ page }, info) => {
  const phone = info.project.name === 'handy';
  const nav = page.getByRole('navigation', { name: 'Hauptnavigation' });
  const today = nav.getByRole('link', { name: 'Heute' });

  await page.goto('/');
  await expect(nav.getByRole('link')).toHaveText(['Heute', 'Rezepte', 'Woche', 'Einkauf']);
  await expect(today).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('h1')).toHaveText('Heute');

  await page.locator('main').getByRole('link', { name: /^Tagebuch/ }).click();
  await expect(page).toHaveURL(/\/diary$/);
  await expect(page.locator('h1')).toHaveText('Tagebuch');
  await expect(today).toHaveAttribute('aria-current', 'true');
  await expect(nav.locator('.nav-item.active')).toHaveCount(1);
  if (phone) await expectNoHorizontalScroll(page);
  await page.locator('main .back-link').click();
  await expect(page).toHaveURL(url => url.pathname === '/');

  await page.locator('main').getByRole('link', { name: /^Auswärts essen/ }).click();
  await expect(page).toHaveURL(/\/eating-out$/);
  await expect(page.locator('.allergy-card').first()).toBeVisible();
  await expect(today).toHaveAttribute('aria-current', 'true');

  // The report below the diary keeps the tab active.
  await page.goto('/diary/report');
  await expect(today).toHaveAttribute('aria-current', 'true');

  await page.goto('/profile');
  await expect(page.locator('main a[href="/diary"]')).toHaveCount(0);
});

test('Today: "Good" is answered in place', async ({ page }) => {
  await page.goto('/');
  const good = page.getByRole('button', { name: 'Gut', exact: true });
  test.skip(await good.isDisabled(), 'another spec logged complaints for today');
  await good.click();
  await expect(good).toHaveAttribute('aria-pressed', 'true');
  expect(new URL(page.url()).pathname).toBe('/');
});
