import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Substitute sheet while cooking (docs/features/substitutes.md): a line with a substitute gets an info button
// next to it that opens the same sheet as on the recipe page; ticking the line still works and
// closing the sheet keeps the step on screen.

const cook = '/recipe/yellow-pasta-cremefraiche/cook';

test('A substitute line opens its sheet while cooking, the line stays tickable', async ({ page }) => {
  await page.goto(cook);
  const prepare = page.locator('#schritt-0');
  const row = prepare.locator('.shop-row').filter({ has: page.locator('.cook-swap__open') }).first();
  const open = row.getByRole('button', { name: /^Mehr zu / });
  await expect(open).toBeVisible();

  // The line next to it is still the tick-off target.
  const line = row.locator('[data-cook-check]');
  await line.click();
  await expect(line).toHaveAttribute('aria-pressed', 'true');

  const sheetId = await open.getAttribute('popovertarget');
  expect(sheetId).not.toBeNull();
  await open.click();
  const sheet = page.locator(`#${sheetId}`);
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { name: / statt / })).toBeVisible();
  await expect(sheet.getByText('Menge', { exact: true })).toBeVisible();
  await expectNoHorizontalScroll(page);

  await sheet.getByRole('button', { name: 'Fertig' }).click();
  await expect(sheet).toBeHidden();
  await expect(prepare).toBeVisible();
  await expect(line).toHaveAttribute('aria-pressed', 'true');
});

test('A later step opens the same sheet from the substitute in its sentence', async ({ page }) => {
  await page.goto(cook);
  const step = await page.locator('[data-step]:not(#schritt-0)').filter({ has: page.locator('.adapted-open') }).first().getAttribute('id');
  expect(step).not.toBeNull();
  await page.goto(`${cook}#${step}`);
  const open = page.locator(`#${step} .adapted-open`).first();
  await expect(open).toBeVisible();
  await open.click();
  await expect(page.locator(`#${await open.getAttribute('popovertarget')}`)).toBeVisible();
});
