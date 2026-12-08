import AxeBuilder from '@axe-core/playwright';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Nährwerte pro Person" at the end of the ingredients (wish 12d, ADR 0031): one collapsed row;
// tapping it opens the eight values with "vom Tag" and the note on what was counted. Recipes
// with too few counted lines show nothing. The demo DB is seeded with the demo food table.

test('The nutrition row opens the values per person and closes again', async ({ page, hasTouch }) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());

  await page.goto('/recipe/yellow-kartoffelgratin');
  const row = page.locator('details.nutri');
  const summary = row.locator('summary');
  await expect(summary).toContainText('Nährwerte pro Person');
  await expect(summary).toContainText(/≈ \d+ kcal · \d+ g Eiwei(ß|ss)/);
  const table = row.getByRole('table', { name: 'Nährwerte pro Person und Anteil am Tagesbedarf' });
  await expect(table).toBeHidden();

  await summary.scrollIntoViewIfNeeded();
  await tap(summary);
  await expect(table).toBeVisible();
  await expect(table.getByRole('rowheader')).toHaveText([
    'Energie', 'Fett', 'davon gesättigte', 'Kohlenhydrate', 'davon Zucker', 'Ballaststoffe', /^Eiwei(ß|ss)$/, 'Salz',
  ]);
  await expect(table.getByRole('columnheader', { name: 'vom Tag' })).toBeVisible();
  await expect(table.getByRole('row').nth(1)).toContainText(/\d+ kcal\s*\d+ %/);
  await expect(row.locator('.nutri__note')).toContainText('öffentlichen Tabellen');
  await expectNoHorizontalScroll(page);

  await tap(summary);
  await expect(table).toBeHidden();
});

test('A recipe with too few counted lines shows no nutrition', async ({ page, isMobile }) => {
  // Phone only: on the desktop, core-flows "Edit recipe and re-score" re-parses the shakshuka,
  // its onion line then counts and the row rightly appears (on the phone that spec edits the gratin).
  test.skip(!isMobile, 'The desktop run edits and re-scores this recipe in core-flows.');
  // The demo shakshuka has a line the demo table does not know (coverage 0.75).
  await page.goto('/recipe/red-shakshuka');
  await expect(page.getByRole('heading', { name: 'Zutaten' })).toBeVisible();
  await expect(page.locator('details.nutri')).toHaveCount(0);
});

// The a11y gate scans the recipe page with the row closed; check the opened table too.
for (const scheme of ['light', 'dark'] as const) {
  test(`No serious a11y violation in the opened nutrition table (${scheme})`, async ({ page, isMobile }) => {
    test.skip(!isMobile, 'Phone only, like the a11y gate.');
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/recipe/yellow-kartoffelgratin');
    await page.locator('details.nutri > summary').click();
    await expect(page.locator('.nutri__table')).toBeVisible();
    const result = await new AxeBuilder({ page }).include('details.nutri')
      .withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
    expect(result.violations.filter(v => v.impact === 'serious' || v.impact === 'critical').map(v => v.id)).toEqual([]);
  });
}
