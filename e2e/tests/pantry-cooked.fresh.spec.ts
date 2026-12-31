import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// docs/features/after-cooking.md: "Fertig" takes what was cooked out of "Zu Hause" by itself, asks
// only about a row without an amount, and one tap puts everything back.
// A recipe no other spec finishes: the same dish within hours counts as one cooking.
// Fresh household (*.fresh.spec.ts): the shared demo household's pantry changes in other specs.
test('After cooking: what was used leaves "At home", and "Rückgängig" puts it back', async ({ page }) => {
  await page.goto('/shopping/pantry');
  await page.locator('#pantry-add-name').fill('Basmatireis');
  await afterPost(page, () => page.getByRole('button', { name: 'Zu Hause eintragen' }).click());
  const row = page.getByRole('button', { name: /^Basmatireis: / });
  await expect(row).toBeVisible();

  await page.goto('/recipe/green-haehnchen-reis/cook');
  // Page through to the last screen like a person.
  const step = page.locator('.cook-step.is-current');
  const next = step.getByRole('link', { name: 'Weiter' });
  while (await next.isVisible()) await next.click();

  await expect(step.getByText('Jetzt leer?')).toBeVisible();
  await step.locator('.chip', { hasText: 'Basmatireis' }).click();
  await expectNoHorizontalScroll(page);
  await step.getByRole('button', { name: 'Fertig', exact: true }).click();

  await expect(page).toHaveURL(/\/recipe\/green-haehnchen-reis\?cooked=/);
  await expect(page.locator('[data-cooked]')).toContainText('Zu Hause abgezogen: Basmatireis');
  await expectNoHorizontalScroll(page);

  await page.goto('/shopping/pantry');
  await expect(row).toHaveCount(0);
  await page.locator('[data-history-link]').click();
  await expect(page).toHaveURL(/\/history\?from=pantry$/);
  const entry = page.locator('[data-history="Cooked"]').first();
  await afterPost(page, () => entry.getByRole('button', { name: 'Rückgängig' }).click());
  await expect(entry).toHaveClass(/history__row--undone/);
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/shopping\/pantry$/);
  await expect(row).toBeVisible();
});
