import { test, expect } from './fixtures';

// The finished dish on its plate (docs/features/after-cooking.md): it lands when the last screen
// opens. The recipes of the fresh household have photos.

// Plate and dish each on their own: the step's slide animates the step's children, and a look into
// the whole subtree is satisfied by the dish alone.
const motions = (page: import('@playwright/test').Page, part: string) => page.locator(`.cook-step.is-current ${part}`)
  .evaluate(el => el.getAnimations().map(a => (a as CSSAnimation).animationName));

for (const reducedMotion of ['no-preference', 'reduce'] as const) {
  test(`The dish lands on its plate on the last screen (${reducedMotion})`, async ({ page }) => {
    await page.emulateMedia({ reducedMotion });
    await page.goto('/recipe/yellow-kartoffelgratin/cook');
    await expect(page.locator('.dish-served')).toHaveCount(1);
    await expect(page.locator('.dish-served')).toBeHidden();

    // Opened by its address, not by turning the steps: a turned step begins a cooking for the whole
    // household, and the cooking pages of the specs next to this one would offer to take it over.
    const last = await page.locator('[data-step]').last().getAttribute('id');
    await page.goto(`/recipe/yellow-kartoffelgratin/cook#${last}`);
    await expect(page.locator('.dish-served')).toBeVisible();
    expect(await page.evaluate(async () => (await (await fetch('/cook-now')).json()).filter((c: { here: boolean }) => c.here))).toEqual([]);
    const motion = reducedMotion === 'reduce' ? 'dish-fades' : 'dish-lands';
    expect(await motions(page, '.dish-served__plate')).toEqual([motion]);
    expect(await motions(page, '.dish-served__dish')).toEqual([motion]);
  });
}

test('A last step with a photo of its own shows the dish once', async ({ page }) => {
  await page.goto('/recipe/green-haehnchen-reis/cook');
  const last = page.locator('.cook-step').last();
  await expect(last).toContainText(/servieren/i);
  await expect(last.locator('.cook-step__picture')).toHaveCount(1);
  await expect(last.locator('.dish-served')).toHaveCount(0);
  await expect(last.locator('[data-scene="serve"]')).toHaveCount(0);
});
