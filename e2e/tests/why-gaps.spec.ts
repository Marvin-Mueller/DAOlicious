import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Lines no rating list knows (ADR 0070): "Why?" names them for the people they matter to, and
// they alone make the recipe yellow "Ungeprüft", never "Passt" or "Mit Anpassung" (ADR 0074).
test('Recipe page: "Why?" names an ingredient that is on none of our lists', async ({ page }, testInfo) => {
  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/entwurf\//);

  const title = `Reis mit Sumach ${testInfo.project.name}`;
  await page.locator('input[name="Form.Title"]').fill(title);
  await page.locator('textarea[name="Form.Ingredients"]').fill('200 g Reis\n1 TL Sumach');
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await expect(page).toHaveURL(/\/recipe\/[^/]+$/, { timeout: 20_000 });
  await expect(page.locator('h1')).toHaveText(title);

  await page.locator('.verdict-panel__details > summary').click(); // the verdict box opens on its label
  const gaps = page.getByTestId('why-gaps');
  await expect(gaps).toBeVisible();
  await expect(gaps).toContainText('Sumach');
  await expect(gaps).toContainText('Selbst prüfen');
  // Nothing to replace, but not checked either: "Ungeprüft", in the yellow tone.
  await expect(page.locator('.verdict-panel__label')).toHaveText('Ungeprüft');
  await expect(page.locator('.verdict-panel')).toHaveClass(/verdict-panel--warn/);
  await expectNoHorizontalScroll(page);
});

// "Vertrage ich" right in that row: one tap puts the line on the person's "tolerates" list, the
// note is gone and the recipe is no longer "Ungeprüft" for them.
test('Recipe page: tapping a line under "Why?" notes it as tolerated', async ({ page }, testInfo) => {
  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  await expect(page).toHaveURL(/\/import\/entwurf\//);

  // A made-up spice per project, so the projects' households never share the noted word.
  const spice = `Testkraut${testInfo.project.name.replace(/[^a-z]/gi, '')}`;
  const title = `Wasser mit ${spice}`;
  await page.locator('input[name="Form.Title"]').fill(title);
  await page.locator('textarea[name="Form.Ingredients"]').fill(`500 ml Wasser\n1 TL ${spice}`);
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await expect(page).toHaveURL(/\/recipe\/[^/]+$/, { timeout: 20_000 });
  await expect(page.locator('.verdict-panel__label')).toHaveText('Ungeprüft');

  // The chips sit in the verdict fold, which opens on its label; after each tap the page comes
  // back on #verdict and the fold stays open (data-keep-open, hash-fold.js).
  await page.locator('.verdict-panel__details > summary').click();
  const offers = page.getByTestId('why-gaps-ok');
  await expect(offers.first()).toBeVisible();
  const count = await offers.count();
  for (let i = 0; i < count; i++) {
    // Each person of "Today for" the line is a gap for answers once; the page reloads in place.
    await page.getByTestId('why-gaps-ok').first().getByRole('button', { name: new RegExp(spice, 'i') }).click();
    await expect(page.getByTestId('why-gaps-noted')).toBeVisible();
    await expect(page.getByTestId('why-gaps-noted')).toContainText(spice);
  }

  await expect(page.getByTestId('why-gaps')).toHaveCount(0);
  await expect(page.locator('.verdict-panel__label')).toHaveText('Passt');
  await expectNoHorizontalScroll(page);
});
