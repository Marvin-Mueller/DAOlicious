import { test, expect, addOwnLine, addRecipeToList, expectNoHorizontalScroll } from './fixtures';

// The drawn food beside the box (docs/features/ingredient-icons.md): from the recipe and for typed
// names alike, a dot where no picture fits, and the names of all lines on one edge.
test('Shopping: each food shows its drawing, other things a quiet dot, and the row still ticks', async ({ page }) => {
  await addRecipeToList(page, 'yellow-kartoffelgratin');
  await page.goto('/shopping');
  await addOwnLine(page, 'Bio-Kartoffeln');
  await addOwnLine(page, 'WC-Papier');

  const row = (name: string) => page.locator('.shop-item', { has: page.getByText(name, { exact: true }) });
  const icon = (name: string) => row(name).locator('.shop-item__icon use');
  await expect(icon('Knoblauch')).toHaveAttribute('href', /#garlic$/);
  await expect(icon('Bio-Kartoffeln')).toHaveAttribute('href', /#potato$/);
  await expect(icon('WC-Papier')).toHaveCount(0);

  const left = async (name: string) => Math.round((await row(name).locator('.shop-item__name').boundingBox())!.x);
  expect(await left('WC-Papier')).toBe(await left('Knoblauch'));
  await expectNoHorizontalScroll(page);

  // The drawing is part of the row, not a control of its own.
  await row('WC-Papier').locator('.shop-item__icon').click();
  await expect(row('WC-Papier')).toHaveAttribute('aria-pressed', 'true');
});
