import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The diary is its own place in the main navigation (ADR 0025, addendum 2026-12-08):
// a tab on phones, a link in the top bar on wide screens, and no longer a row in Settings.

test('Diary: the tab opens it and stays active, Settings no longer lists it', async ({ page }, info) => {
  const phone = info.project.name === 'handy';
  const nav = page.getByRole('navigation', { name: phone ? 'Hauptnavigation' : 'Hauptnavigation oben' });

  await page.goto('/');
  const tab = nav.getByRole('link', { name: 'Tagebuch' });
  await expect(tab).toBeVisible();
  await tab.click();

  await expect(page).toHaveURL(/\/tagebuch$/);
  await expect(page.locator('h1')).toHaveText('Tagebuch');
  await expect(nav.getByRole('link', { name: 'Tagebuch' })).toHaveAttribute('aria-current', 'page');
  await expect(nav.locator('.nav-item.active')).toHaveCount(1);
  if (phone) await expectNoHorizontalScroll(page);

  // The report below the diary keeps the tab active.
  await page.goto('/tagebuch/bericht');
  await expect(nav.getByRole('link', { name: 'Tagebuch' })).toHaveAttribute('aria-current', 'true');

  await page.goto('/profile');
  await expect(page.locator('main a[href="/tagebuch"]')).toHaveCount(0);
});
