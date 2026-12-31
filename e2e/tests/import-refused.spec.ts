import type { Page } from '@playwright/test';
import { test, expect, afterPost } from './fixtures';
import { openHeld } from './held-refresh';

// A refused import link shakes its field once after each try (css/motion.css): again on a second
// try, never when the page opens.

test.use({ serviceWorkers: 'block' });

const linkField = (page: Page) => page.locator('#recipe-words');

// The names of all shakes started since the page opened; a look at the running ones could miss one.
async function watchShakes(page: Page): Promise<() => Promise<string[]>> {
  await page.addInitScript(() => {
    const w = window as unknown as { shakes: string[] };
    w.shakes = [];
    document.addEventListener('animationstart', e => {
      if ((e.target as Element).matches('[data-refused]')) w.shakes.push(e.animationName);
    }, true);
  });
  return () => page.evaluate(() => (window as unknown as { shakes: string[] }).shakes);
}

async function tryRefusedLink(page: Page): Promise<void> {
  await linkField(page).fill('https://kuchen/rezept');
  await afterPost(page, () => page.getByRole('button', { name: 'Hinzufügen', exact: true }).click());
  await expect(linkField(page)).toHaveAttribute('aria-invalid', 'true');
}

test('Import: a refused link shakes the field after every try', async ({ page }) => {
  const shakes = await watchShakes(page);
  await page.goto('/import');
  await expect(linkField(page)).not.toHaveAttribute('aria-invalid', 'true');
  expect(await shakes()).toEqual([]);

  await tryRefusedLink(page);
  await expect.poll(shakes).toHaveLength(1);
  await expect(linkField(page)).toHaveAccessibleDescription(/vollständigen Link/);
  await expect(page.locator('#words-refused')).toBeInViewport();
  await tryRefusedLink(page);
  await expect.poll(shakes).toHaveLength(2);
  const [first, second] = await shakes();
  expect(second).not.toBe(first);

  await page.goto('/import');
  await expect(linkField(page)).not.toHaveAttribute('aria-invalid', 'true');
  expect(await shakes()).toEqual([]);
});

test('Import: a link typed during a live refresh stays after a refusal', async ({ page }) => {
  await page.goto('/import');
  const held = await openHeld(page, '/import', undefined, () => tryRefusedLink(page));
  await held.refresh();
  await held.onItsWay();
  const link = 'https://www.chefkoch.de/rezepte/1';
  await linkField(page).fill(link);
  await held.land();
  await expect(linkField(page)).not.toHaveAttribute('aria-invalid', 'true');
  await expect(linkField(page)).toHaveValue(link);
});
