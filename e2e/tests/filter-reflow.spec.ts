import { test, expect } from './fixtures';
import type { Page } from '@playwright/test';

// The recipe list answers a filter (docs/features/redesign.md): cards that stay glide to their new place, dropped
// ones fade out, new ones fade in (js/page-motion.js, move "filter"). Only after a tap that
// changes the list, never on load, on back or while typing; reduced motion cross-fades.

type Reflow = { type: string; stay: number; glided: number; left: number; came: number };
type ReflowWindow = Window & { __reflows: Reflow[] };

// Notes for every move which cards take part, read once the browser has both pictures.
async function recordReflows(page: Page): Promise<void> {
  await page.addInitScript(() => {
    const w = window as unknown as ReflowWindow;
    w.__reflows = [];
    const start = document.startViewTransition?.bind(document);
    if (!start) return;
    document.startViewTransition = ((arg: { types: string[] }) => {
      const transition = start(arg as never);
      transition.ready.then(() => {
        const cards = (part: string) => new Map(document.getAnimations()
          .map(a => a.effect as KeyframeEffect)
          .filter(e => e.pseudoElement?.startsWith(`::view-transition-${part}(card-`))
          .map(e => [e.pseudoElement!.match(/card-\d+/)![0], e] as const));
        const before = cards('old');
        const after = cards('new');
        const stay = [...before.keys()].filter(name => after.has(name));
        const place = (transform: unknown) => {
          const { m41, m42 } = new DOMMatrixReadOnly(String(transform));
          return { x: m41, y: m42 };
        };
        const groups = cards('group');
        w.__reflows.push({
          type: arg.types.join(),
          stay: stay.length,
          glided: stay.filter(name => {
            const frames = groups.get(name)?.getKeyframes() ?? [];
            if (frames.length < 2) return false;
            const [from, to] = [place(frames[0].transform), place(frames.at(-1)!.transform)];
            return Math.hypot(from.x - to.x, from.y - to.y) > 1;
          }).length,
          left: before.size - stay.length,
          came: after.size - stay.length,
        });
      }, () => { });
      return transition;
    }) as unknown as typeof document.startViewTransition;
  });
}

const reflows = (page: Page) => page.evaluate(() => (window as unknown as ReflowWindow).__reflows);
const settled = async (page: Page) => {
  await expect.poll(() => page.evaluate(() => document.documentElement.matches(':active-view-transition'))).toBe(false);
  // Nothing stays named once the cards have arrived.
  await expect(page.locator('[data-move-card]')).toHaveCount(0);
};

async function onlyVegetarian(page: Page): Promise<void> {
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  const sheet = page.locator('#filter-sheet');
  await sheet.locator('label.chip', { hasText: 'Vegetarisch' }).click();
  await sheet.locator('[data-filter-apply]').click();
  await expect(page).toHaveURL(/diet=vegetarisch/);
  await expect(sheet).toBeHidden();
}

test('Cards glide to their new place when a filter comes and goes, every time', async ({ page }) => {
  await recordReflows(page);
  await page.goto('/recipes?showRed=true');
  await expect(page.locator('.recipe-list')).toBeVisible();
  expect(await reflows(page)).toEqual([]);

  for (const round of [1, 2]) {
    await onlyVegetarian(page);
    await expect.poll(() => reflows(page)).toHaveLength(round * 2 - 1);
    await settled(page);
    await page.locator('.active-filters a', { hasText: 'Vegetarisch' }).click();
    await expect(page).not.toHaveURL(/diet=/);
    await expect.poll(() => reflows(page)).toHaveLength(round * 2);
    await settled(page);
  }
  const seen = await reflows(page);
  expect(seen.map(r => r.type)).toEqual(['filter,from-sheet', 'filter', 'filter,from-sheet', 'filter']);
  for (const [i, move] of seen.entries()) {
    expect(move.glided, `move ${i + 1}`).toBeGreaterThan(0);
    expect(i % 2 === 0 ? move.left : move.came, `move ${i + 1}`).toBeGreaterThan(0);
  }
});

test('Another order moves the cards, back, a reload and typing do not', async ({ page }) => {
  await recordReflows(page);
  await page.goto('/recipes?showRed=true');
  await page.locator('.list-tools__sort').click();
  await page.locator('#sort-sheet a', { hasText: 'Schnellste zuerst' }).click();
  await expect(page).toHaveURL(/sort=zeit/);
  await expect(page.locator('#sort-sheet')).toBeHidden();
  await expect.poll(() => reflows(page)).toHaveLength(1);
  await settled(page);
  expect((await reflows(page))[0]).toMatchObject({ type: 'filter,from-sheet' });
  expect((await reflows(page))[0].glided).toBeGreaterThan(0);

  await page.goBack();
  await expect(page).not.toHaveURL(/sort=zeit/);
  await expect(page.locator('.list-tools__sort')).not.toContainText('Schnellste zuerst');
  await page.locator('form[data-filter-form] input[name="q"]').pressSequentially('kartoffel');
  await expect(page).toHaveURL(/q=kartoffel/);
  await page.keyboard.press('Enter');
  await page.waitForTimeout(500);
  expect(await reflows(page)).toHaveLength(1);

  await page.reload();
  await expect(page.locator('.recipe-list')).toBeVisible();
  expect(await reflows(page)).toEqual([]);
});

test('Reduced motion: the filtered list only cross-fades', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await recordReflows(page);
  await page.goto('/recipes?showRed=true');
  await onlyVegetarian(page);
  await expect.poll(() => reflows(page)).toEqual([{ type: 'fade', stay: 0, glided: 0, left: 0, came: 0 }]);
  await settled(page);
});
