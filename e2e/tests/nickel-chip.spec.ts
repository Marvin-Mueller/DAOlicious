import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Nickel on the person page (wish 9b): the chip sits behind "More", next to a one-line note
// that it is meant for a diagnosed nickel allergy. Nothing is saved, so the shared demo data
// stays as it is.
test('Settings: the nickel chip sits under "More" with its note', async ({ page }) => {
  await page.goto('/profile/person/neu');
  const form = page.locator('form[action="/profile/speichern"]');
  const nickel = form.locator('input[name="avoid"][value="Nickel"]');
  const more = form.locator('details.more:has(input[name="avoid"][value="Nickel"])');
  const chip = form.locator('label.chip:has(input[name="avoid"][value="Nickel"])');

  await expect(chip).toBeHidden();
  await more.locator('summary').click();
  await expect(chip).toBeVisible();
  await expect(more.locator('p.hint')).toContainText(/Nickel/i);

  await chip.click();
  await expect(nickel).toBeChecked();
  await expectNoHorizontalScroll(page);
  await chip.click();
  await expect(nickel).not.toBeChecked();
});
