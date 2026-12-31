import { test, expect } from './fixtures';

// The finished dish on its plate (docs/features/after-cooking.md): it lands when the last screen
// opens. The recipes of the fresh household have photos.

const motions = (page: import('@playwright/test').Page) => page.locator('.cook-step.is-current .dish-served')
  .evaluate(plate => plate.getAnimations({ subtree: true }).map(a => (a as CSSAnimation).animationName));

for (const reducedMotion of ['no-preference', 'reduce'] as const) {
  test(`The dish lands on its plate on the last screen (${reducedMotion})`, async ({ page }) => {
    await page.emulateMedia({ reducedMotion });
    await page.goto('/recipe/yellow-kartoffelgratin/cook');
    await expect(page.locator('.dish-served')).toHaveCount(1);
    await expect(page.locator('.dish-served')).toBeHidden();

    const next = page.locator('.cook-step.is-current a.btn--primary[data-cook-go]');
    while (await next.count()) await next.click();
    await expect(page.locator('.dish-served')).toBeVisible();
    expect(await motions(page)).toContain(reducedMotion === 'reduce' ? 'dish-fades' : 'dish-lands');
  });
}
