import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Download everything" on the privacy page: one tap gives a dated ZIP and the
// page stays where it is (no navigation, no error page).
test('Privacy page downloads everything as a dated ZIP', async ({ page, hasTouch }) => {
  await page.goto('/datenschutz');
  const button = page.locator('a[href="/daten/export"]');
  await expect(button).toBeVisible();
  await expectNoHorizontalScroll(page);

  const [download] = await Promise.all([page.waitForEvent('download'), hasTouch ? button.tap() : button.click()]);
  expect(download.suggestedFilename()).toMatch(/^daolicious-\d{4}-\d{2}-\d{2}\.zip$/);
  expect(await download.failure()).toBeNull();

  await expect(page).toHaveURL(/\/datenschutz$/);
  await expect(button).toBeVisible();
});
