import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Ticked-off ingredients are shared between the recipe page and the cooking mode
// (sessionStorage per recipe), and the cooking mode's step screens can tick them too.

const recipe = '/recipe/green-haehnchen-reis';

test('Ingredients ticked on the recipe page show in the cooking mode and back', async ({ page }) => {
  await page.goto(recipe);
  const boxes = page.locator('[data-checks] input[data-check-key]');
  await boxes.nth(0).locator('xpath=..').click();
  await expect(boxes.nth(0)).toBeChecked();
  await expect(boxes.nth(1)).not.toBeChecked();

  // The first screen of the cooking mode shows the chicken as ready.
  await page.goto(`${recipe}/cook`);
  await expect(page.locator('#schritt-0 [data-cook-check="0"]')).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('#schritt-0 [data-cook-check="1"]')).toHaveAttribute('aria-pressed', 'false');
  // The amount sits in a column of its own and is struck through with the name.
  await expect(page.locator('#schritt-0 [data-cook-check="0"] .amount-line__qty')).toHaveCSS('text-decoration-line', 'line-through');
  await expect(page.locator('#schritt-0 [data-cook-check="1"] .amount-line__qty')).toHaveCSS('text-decoration-line', 'none');

  // A later step uses the rice: ticking it there marks it on every screen.
  const step = await page.locator('[data-step]:not(#schritt-0)').filter({ has: page.locator('[data-cook-check="1"]') }).first().getAttribute('id');
  await page.goto(`${recipe}/cook#${step}`);
  const rice = page.locator(`#${step} [data-cook-check="1"]`);
  await expect(rice).toBeVisible();
  await rice.click();
  await expect(rice).toHaveAttribute('aria-pressed', 'true');
  await expect(page.locator('#schritt-0 [data-cook-check="1"]')).toHaveAttribute('aria-pressed', 'true');
  await expectNoHorizontalScroll(page);

  // Back on the recipe page both lines are ticked; untick one, it stays unticked after a reload.
  await page.goto(recipe);
  await expect(boxes.nth(0)).toBeChecked();
  await expect(boxes.nth(1)).toBeChecked();
  await boxes.nth(1).locator('xpath=..').click();
  await expect(boxes.nth(1)).not.toBeChecked();
  await page.reload();
  await expect(boxes.nth(0)).toBeChecked();
  await expect(boxes.nth(1)).not.toBeChecked();
});

test('A tick draws itself on the tap, and is simply there after a reload', async ({ page }) => {
  await page.addInitScript(() => {
    const drawn: string[] = [];
    Object.assign(window, { drawn });
    document.addEventListener('transitionrun', e => {
      const line = (e.target as Element).closest('[data-cook-check]');
      if (line && e.propertyName === 'clip-path') drawn.push((line as HTMLElement).dataset.cookCheck!);
    }, true);
  });
  const drawn = () => page.evaluate(() => [...new Set((window as unknown as { drawn: string[] }).drawn)]);

  await page.goto(`${recipe}/cook`);
  const first = page.locator('#schritt-0 [data-cook-check="0"]');
  await first.click();
  await expect.poll(drawn).toEqual(['0']);

  await page.reload();
  await expect(first).toHaveAttribute('aria-pressed', 'true');
  // The next tap draws only its own line: the restored one never ran.
  await page.locator('#schritt-0 [data-cook-check="1"]').click();
  await expect.poll(drawn).toEqual(['1']);
  await first.click();
  await expect.poll(drawn).toEqual(['1', '0']);
});
