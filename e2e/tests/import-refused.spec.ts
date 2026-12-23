import { test, expect } from './fixtures';

// A refused import link shakes its field once after each try (css/motion.css): again on a second
// try, never when the page opens.
test('Import: a refused link shakes the field after every try', async ({ page }) => {
  await page.goto('/import');
  const field = page.locator('.field:has(#recipe-url)');
  const input = page.locator('#recipe-url');
  const shakes = () => field.evaluate(el => el.getAnimations().filter(a => a.playState === 'running').map(a => (a as CSSAnimation).animationName));
  expect(await shakes()).toEqual([]);
  await expect(input).not.toHaveAttribute('aria-invalid', 'true');

  const tryLink = async () => {
    await input.fill('https://kuchen/rezept');
    await page.getByRole('button', { name: 'Importieren' }).click();
    await expect(input).toHaveAttribute('aria-invalid', 'true');
  };
  await tryLink();
  await expect.poll(shakes).toHaveLength(1);
  const first = (await shakes())[0];
  await expect.poll(shakes).toEqual([]);
  await tryLink();
  await expect.poll(shakes).toHaveLength(1);
  expect((await shakes())[0]).not.toBe(first);

  await page.goto('/import');
  await expect(input).not.toHaveAttribute('aria-invalid', 'true');
  expect(await shakes()).toEqual([]);
});
