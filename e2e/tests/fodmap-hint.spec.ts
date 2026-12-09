import { test, expect, expectNoHorizontalScroll } from './fixtures';

// FODMAP groups on the person page (idea from #393): fructans, GOS, sorbitol and mannitol sit in
// the "Sugars and FODMAP" group behind "All N" (ADR 0029) and share one quiet line that the
// published tables disagree. Said once per chip block, and it stays while any of its chips
// does when searching. Nothing is saved, so the shared demo data stays as it is.
test('Settings: the FODMAP chips share one certainty note', async ({ page }) => {
  await page.goto('/profile/person/neu');
  const form = page.locator('form[action="/profile/speichern"]');
  const all = form.locator('details.traits__all');
  const group = all.locator('[data-trait-group]', { hasText: 'Zucker und FODMAP' });
  const notes = group.locator('[data-trait-hint]', { hasText: 'veröffentlichten Tabellen' });
  const chip = (trait: string) => form.locator(`label.chip:has(input[name="avoid"][value="${trait}"])`);

  await all.locator('.more__summary').click();
  await expect(chip('Gos')).toBeVisible();
  await expect(notes).toHaveCount(1);
  await expect(notes).toBeVisible();

  // The note stays while one of its chips is left, and goes with the last one.
  const search = all.getByRole('searchbox', { name: 'Allergien und mehr durchsuchen' });
  await search.fill('mannit');
  await expect(chip('Gos')).toBeHidden();
  await expect(chip('Mannitol')).toBeVisible();
  await expect(notes).toBeVisible();
  await search.fill('fruktose');
  await expect(chip('Fructose')).toBeVisible();
  await expect(notes).toBeHidden();
  await search.fill('');
  await expect(notes).toBeVisible();

  // Ticked, GOS moves up to the chosen traits and takes the note along; the group keeps its own.
  await chip('Gos').click();
  await expect(form.locator('input[name="avoid"][value="Gos"]')).toBeChecked();
  await expect(form.locator('[data-trait-hint]', { hasText: 'veröffentlichten Tabellen' }).first()).toBeVisible();
  await expectNoHorizontalScroll(page);
  await chip('Gos').click();
  await expect(form.locator('input[name="avoid"][value="Gos"]')).not.toBeChecked();
});
