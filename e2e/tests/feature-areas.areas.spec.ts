import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Switchable areas (ADR 0078). Switching an area off changes the tab bar and pages of the
// whole household, so this spec runs in its own project (handy-areas) against the fresh
// household, after the first-run specs and before the fresh specs (playwright.config.ts).
// It leaves every area on again at the end.
test('Areas: chosen on the first-setup card, switched in the settings, gone from tabs and recipe', async ({ page }) => {
  const tabs = page.locator('nav.tabbar');

  // First setup: every area is on; one chip tapped off, the diary tab is gone after saving.
  await page.goto('/');
  const setup = page.locator('.setup-hint');
  await expect(setup).toBeVisible();
  await setup.locator('#setup-name').fill('Kim');
  const diaryChip = setup.locator('label.chip', { hasText: 'Tagebuch' });
  await expect(diaryChip.locator('input')).toBeChecked();
  await diaryChip.click();
  await expect(diaryChip.locator('input')).not.toBeChecked();
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => setup.getByRole('button', { name: 'Los geht’s' }).click());
  await expect(tabs.locator('[data-tour="nav-diary"]')).toHaveCount(0);
  await expect(tabs.locator('[data-tour="nav-plan"]')).toBeVisible();

  // Settings → Bereiche: a switch saves on its own; the week tab goes and stays gone.
  await page.goto('/profile');
  await page.getByRole('link', { name: /^Bereiche/ }).click();
  await expect(page).toHaveURL(/\/profile\/areas$/);
  const week = page.locator('#area-WeekPlan');
  await expect(page.locator('#area-Diary')).not.toBeChecked();
  await afterPost(page, () => page.locator('label[for="area-WeekPlan"]').click());
  await expect(tabs.locator('[data-tour="nav-plan"]')).toHaveCount(0);
  await page.reload();
  await expect(week).not.toBeChecked();
  await afterPost(page, () => page.locator('label[for="area-WeekPlan"]').click());
  await page.goto('/');
  await expect(tabs.locator('[data-tour="nav-plan"]')).toBeVisible();
  await page.goto('/profile/areas');

  // Shopping off: costs (its dependent switch) disappear, the recipe loses "on the list".
  await expect(page.locator('label[for="area-Budget"]')).toBeVisible();
  await afterPost(page, () => page.locator('label[for="area-Shopping"]').click());
  await expect(page.locator('label[for="area-Budget"]')).toBeHidden();
  await expect(tabs.locator('[data-tour="nav-shopping"]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('form.shop-cta')).toHaveCount(0);
  await expect(page.locator('button[form="shop-cta"]')).toHaveCount(0);
  await expect(page.locator('h1').first()).toBeVisible();

  // Tidy up: every area on again for the fresh specs.
  await page.goto('/profile/areas');
  await afterPost(page, () => page.locator('label[for="area-Shopping"]').click());
  await afterPost(page, () => page.locator('label[for="area-Diary"]').click());
  for (const area of ['WeekPlan', 'Shopping', 'Budget', 'EatingOut', 'Diary', 'Nutrition']) {
    await expect(page.locator(`#area-${area}`)).toBeChecked();
  }
  await page.goto('/recipe/yellow-kartoffelgratin');
  await expect(page.locator('form.shop-cta')).toHaveCount(1);
  await expect(page.locator('button[form="shop-cta"]')).toHaveCount(1);
});
