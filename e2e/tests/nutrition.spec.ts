import AxeBuilder from '@axe-core/playwright';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Nährwerte" after the steps (ADR 0031): a fact label "Pro Portion" with the eight values,
// "vom Tag" and the note on what was counted. Recipes with too few counted lines name what is missing instead.
// The demo DB is seeded with the demo food table.

test('The nutrition label shows the values per serving after the steps', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin');
  const section = page.getByRole('region', { name: 'Nährwerte' });
  // Folded: the heading with the energy per serving; a tap opens the label.
  const summary = section.locator('.fold__summary');
  await expect(summary).toContainText(/\d+ kcal/);
  await expect(section.locator('.fact-label')).toBeHidden();
  await summary.click();
  await expect(section.locator('.fact-label__title')).toHaveText('Pro Portion');
  const table = section.getByRole('table', { name: 'Nährwerte pro Person und Anteil am Tagesbedarf' });
  await expect(table).toBeVisible();
  await expect(table.getByRole('rowheader')).toHaveText([
    'Energie', 'Fett', 'davon gesättigte', 'Kohlenhydrate', 'davon Zucker', 'Ballaststoffe', /^Eiwei(ß|ss)$/, 'Salz',
  ]);
  await expect(table.getByRole('columnheader', { name: 'vom Tag' })).toBeVisible();
  await expect(table.getByRole('row').nth(1)).toContainText(/\d+ kcal\s*\d+ %/);
  await expect(section.locator('.fact-label__foot')).toContainText('öffentlichen Tabellen');

  // After the steps, as on paper: steps first, then the label.
  const steps = await page.getByRole('heading', { name: 'Zubereitung' }).boundingBox();
  const label = await section.boundingBox();
  expect(label!.y).toBeGreaterThan(steps!.y);
  await expectNoHorizontalScroll(page);
});

test('Rough values already say so while folded', async ({ page }) => {
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  await expect(page.locator('.nutri .fold__value')).toHaveText(/^ca\. \d+ kcal$/);
});

test('A recipe with too few counted lines says what is missing', async ({ page, isMobile }) => {
  // Phone only: on the desktop, core-flows "Edit recipe and re-score" re-parses the shakshuka,
  // its lines then count differently (on the phone that spec edits the gratin).
  test.skip(!isMobile, 'The desktop run edits and re-scores this recipe in core-flows.');
  // The demo shakshuka has a line the demo table does not know (coverage 0.6).
  await page.goto('/recipe/red-shakshuka');
  await expect(page.getByRole('heading', { name: 'Zutaten' })).toBeVisible();
  const section = page.getByRole('region', { name: 'Nährwerte' });
  await expect(section.locator('.fold__value')).toHaveText('zu wenig Angaben');
  await section.locator('.fold__summary').click();
  await expect(section.getByText(/^Menge oder Nährwerte fehlen bei: .+\.$/)).toBeVisible();
  await expect(section.locator('.fact-label')).toHaveCount(0);
});

for (const scheme of ['light', 'dark'] as const) {
  test(`No serious a11y violation in the nutrition label (${scheme})`, async ({ page, isMobile }) => {
    test.skip(!isMobile, 'Phone only, like the a11y gate.');
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/recipe/yellow-kartoffelgratin');
    await page.locator('.nutri .fold__summary').click();
    await expect(page.locator('.nutri__table')).toBeVisible();
    const result = await new AxeBuilder({ page }).include('.nutri')
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
    expect(result.violations.filter(v => v.impact === 'serious' || v.impact === 'critical').map(v => v.id)).toEqual([]);
  });
}
