import AxeBuilder from '@axe-core/playwright';
import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Nährwerte" (ADR 0031): the energy in the strip under the title opens a fact label "Pro Portion" with the eight values,
// "vom Tag" and the note on what was counted. Recipes with too few counted lines name what is missing instead.
// The demo DB is seeded with the demo food table.

const energy = (page: Page) => page.locator('.fact-strip [popovertarget="nutrition-sheet"]');

test('The nutrition label opens from the energy under the title', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin');
  const section = page.locator('#nutrition-sheet');
  await expect(section).toBeHidden();
  await energy(page).click();
  await expect(section.locator('.fact-label__title')).toHaveText('Pro Portion');
  const table = section.getByRole('table', { name: 'Nährwerte pro Person und Anteil am Tagesbedarf' });
  await expect(table).toBeVisible();
  await expect(table.getByRole('rowheader')).toHaveText([
    'Energie', 'Fett', 'davon gesättigte', 'Kohlenhydrate', 'davon Zucker', 'Ballaststoffe', /^Eiwei(ß|ss)$/, 'Salz',
  ]);
  await expect(table.getByRole('columnheader', { name: 'vom Tag' })).toBeVisible();
  await expect(table.getByRole('row').nth(1)).toContainText(/\d+ kcal\s*\d+ %/);
  await expect(section.locator('.fact-label__foot')).toContainText('öffentlichen Tabellen');

  await expectNoHorizontalScroll(page);

  // On paper the label stands after the steps, without a tap, and the people stand with the ingredients.
  await page.keyboard.press('Escape');
  await expect(page.locator('.fact-strip .fact-strip__tap')).toHaveCount(1);
  await page.emulateMedia({ media: 'print' });
  const paper = page.locator('.nutri .fact-label');
  await expect(paper).toBeVisible();
  const steps = await page.getByRole('heading', { name: 'Zubereitung' }).boundingBox();
  expect((await paper.boundingBox())!.y).toBeGreaterThan(steps!.y);
  await expect(energy(page)).toBeVisible();
  await expect(page.locator('.fact-strip .fact-strip__tap')).toBeHidden();
});

test('Rough values already say so under the title', async ({ page }) => {
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  await expect(energy(page)).toContainText(/ca\. \d+ kcal/);
});

test('A recipe with too few counted lines says what is missing', async ({ page, isMobile }) => {
  // Phone only: on the desktop, core-flows "Edit recipe and re-score" re-parses the shakshuka,
  // its lines then count differently (on the phone that spec edits the gratin).
  test.skip(!isMobile, 'The desktop run edits and re-scores this recipe in core-flows.');
  // The demo shakshuka has a line the demo table does not know (coverage 0.6).
  await page.goto('/recipe/red-shakshuka');
  await expect(page.getByRole('heading', { name: 'Zutaten' })).toBeVisible();
  await expect(energy(page)).toHaveAccessibleName(/zu wenig Angaben/);
  await energy(page).click();
  const sheet = page.locator('#nutrition-sheet');
  await expect(sheet.getByText(/^Menge oder Nährwerte fehlen bei: .+\.$/)).toBeVisible();
  await expect(sheet.locator('.fact-label')).toHaveCount(0);
});

for (const scheme of ['light', 'dark'] as const) {
  test(`No serious a11y violation in the nutrition label (${scheme})`, async ({ page, isMobile }) => {
    test.skip(!isMobile, 'Phone only, like the a11y gate.');
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/recipe/yellow-kartoffelgratin');
    await energy(page).click();
    await expect(page.locator('#nutrition-sheet .nutri__table')).toBeVisible();
    const result = await new AxeBuilder({ page }).include('#nutrition-sheet')
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
    expect(result.violations.filter(v => v.impact === 'serious' || v.impact === 'critical').map(v => v.id)).toEqual([]);
  });
}
