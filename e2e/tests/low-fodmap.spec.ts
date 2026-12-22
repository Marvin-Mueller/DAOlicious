import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

// "Low FODMAP" on the person page: one tap ticks the five FODMAP groups and the
// lactose switch, opens "All" so the new groups are visible, and a second tap clears them.
// Nothing is saved, so the shared demo data stays as it is.
test('Settings: the low-FODMAP chip ticks all FODMAP groups and lactose', async ({ page }) => {
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  const lactose = form.locator('input[name="lactose"]');
  // Tap the switch like a person (no forced click): with the age group above it, the switch
  // starts below the fold on the phone, where a forced click lands on the bottom tab bar.
  const lactoseToggle = form.locator('label[for="lactose"]');
  await expect(lactose).toBeChecked();
  await openPersonSheet(page, 'intolerances');
  await lactoseToggle.click();
  await expect(lactose).not.toBeChecked();

  const groups = ['Fructose', 'Sorbitol', 'Fructans', 'Gos', 'Mannitol'];
  const box = (value: string) => form.locator(`input[name="avoid"][value="${value}"]`);
  const shortcut = form.locator('input[name="lowFodmap"]');
  const chipOf = (input: string) => form.locator('label.chip', { has: page.locator(input) });
  const chip = chipOf('input[name="lowFodmap"]');
  const groupChip = (value: string) => chipOf(`input[name="avoid"][value="${value}"]`);

  await openPersonSheet(page, 'allergies');
  // What the shortcut ticks is said only once it is chosen.
  const explained = form.locator('[data-low-fodmap] > .hint');
  await expect(explained).toBeHidden();
  await chip.click();
  await expect(shortcut).toBeChecked();
  await expect(explained).toBeVisible();
  for (const g of groups) await expect(box(g)).toBeChecked();
  await expect(lactose).toBeChecked();
  await expect(form.locator('.traits__all')).toHaveAttribute('open', '');
  await expect(groupChip('Gos')).toBeVisible();
  await expect(box('Egg')).not.toBeChecked();
  await expectNoHorizontalScroll(page);

  // Unticking one group unticks the shortcut; ticking it again ticks the shortcut.
  await groupChip('Mannitol').click();
  await expect(shortcut).not.toBeChecked();
  await groupChip('Mannitol').click();
  await expect(shortcut).toBeChecked();

  await openPersonSheet(page, 'intolerances');
  // Turning lactose off unticks the shortcut but keeps the five groups (no silent switch back on).
  await lactoseToggle.click();
  await expect(lactose).not.toBeChecked();
  await expect(shortcut).not.toBeChecked();
  for (const g of groups) await expect(box(g)).toBeChecked();
  await expect(form.locator('input[name="lowFodmapWas"]')).toHaveValue('false');
  await lactoseToggle.click();
  await expect(lactose).toBeChecked();
  await expect(shortcut).toBeChecked();

  // The picker search treats the shortcut like a chip and brings it back when cleared.
  await openPersonSheet(page, 'allergies');
  const search = form.locator('[data-trait-search]');
  await search.fill('sesam');
  await expect(chip).toBeHidden();
  await search.fill('');
  await expect(chip).toBeVisible();

  await chip.click();
  for (const g of groups) await expect(box(g)).not.toBeChecked();
});
