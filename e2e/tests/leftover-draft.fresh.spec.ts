import { test, expect, expectNoHorizontalScroll, openSavedRecipe } from './fixtures';

// (docs/features/leftovers.md): when no recipe uses the words under "Ich habe noch", the empty state
// offers "Rezept daraus entwerfen". scripts/e2e.sh gives the fresh household a fixed model
// answer (e2e/fixtures/generated-draft.json): the reading job runs for real, no request leaves.
test('Ich habe noch: nothing fits, draft a recipe, check it and save it', { tag: '@ingest' }, async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/?showRed=true&have=Pastinake&have=Hirse');
  await expect(page.locator('.empty__title')).toHaveText('Kein Rezept braucht das');
  const draft = page.locator('form.leftover-draft');
  await expect(draft.locator('.leftover-draft__hint')).toContainText('Du prüfst ihn');
  await expectNoHorizontalScroll(page);
  await draft.getByRole('button', { name: 'Rezept daraus entwerfen' }).click();

  // The draft page says where it came from; nothing is rated or stored yet.
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 30_000 });
  await expect(page.locator('.notice', { hasText: 'Von der KI entworfen' })).toBeVisible();
  await expect(page.locator('input[name="Form.Title"]')).toHaveValue('Hirse-Pfanne mit Pastinake');
  await expect(page.locator('textarea[name="Form.Ingredients"]')).toHaveValue(/150 g Hirse/);
  await expectNoHorizontalScroll(page);

  // Saving rates it like any recipe; the recipe page names the origin.
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await openSavedRecipe(page, 'Hirse-Pfanne mit Pastinake', 30_000);
  await expect(page.locator('h1')).toHaveText('Hirse-Pfanne mit Pastinake');
  await expect(page.getByText('Von der KI entworfen, von dir geprüft')).toBeVisible();

  // Clean up: the fresh household is shared, so a retry must find the empty state again.
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.getByRole('button', { name: 'Rezept löschen' }).click();
  await expect(page).toHaveURL(/[?&]deleted=/);
  await page.goto('/?showRed=true&have=Pastinake&have=Hirse');
  await expect(page.locator('.empty__title')).toHaveText('Kein Rezept braucht das');
  expect(errors).toEqual([]);
});
