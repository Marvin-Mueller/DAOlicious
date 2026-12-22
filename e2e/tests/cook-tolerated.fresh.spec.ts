import type { Page } from '@playwright/test';
import { test, expect, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// "Nein" on the cooking mode's last screen leads to the recipe page, where "Wie war's?" opens
// and asks which ingredient it was (the learning step). The cooking mode keeps a plain full post
// for this answer, unlike the instant answers on the recipe page (ADR 0089), so the redirect
// keeps its "#vertragen". Fresh household and its own person per test, so no other spec sees
// the answers.
const recipe = 'yellow-kartoffelgratin';

// A fresh person picked for "Today for", on the cooking mode's last screen; deleted afterwards.
async function onLastScreen(page: Page, run: (id: string) => Promise<void>) {
  const name = `Koch ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await savePerson(page);
  await page.goto('/profile');
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  const id = decodeURIComponent(page.url().split('/').pop()!);
  try {
    await page.goto(`/for/choose?person=${encodeURIComponent(id)}&returnUrl=%2Frecipe%2F${recipe}%2Fcook`);
    const lastId = await page.locator('[data-step]').last().getAttribute('id');
    await page.goto(`/recipe/${recipe}/cook#${lastId}`);
    await run(id);
  } finally {
    await deletePerson(page, id);
  }
}

test('Cooking mode: "Nein" on the last screen asks which ingredient it was', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await onLastScreen(page, async id => {
    const quick = page.locator(`#vertragen-jetzt form.tried__quick:has(input[name=personId][value="${id}"])`);
    await expect(quick).toBeVisible();
    await expect(quick).not.toHaveAttribute('data-instant');

    await quick.getByRole('button', { name: 'Nein' }).click();

    await expect(page).toHaveURL(new RegExp(`/recipe/${recipe}#vertragen$`));
    const learn = page.locator(`#vertragen form.tried__learn:has(input[name=personId][value="${id}"])`);
    await expect(learn).toBeVisible();
    await expect(learn).toContainText('Lag es an einer dieser Zutaten?');
  });
});

// The substitute answer saves in the background and must not re-render the cooking mode, which
// would start it again from its first screen.
test('Cooking mode: answering "Hat der Ersatz geklappt?" stays on the last screen', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await onLastScreen(page, async () => {
    const swap = page.locator('#vertragen-jetzt form[action="/recipes/substitute-worked"]').first();
    await expect(swap).toBeVisible();
    await expect(swap).not.toHaveAttribute('data-instant-refresh');
    const yes = swap.getByRole('button', { name: 'Ja' });

    const saved = page.waitForResponse(r => r.url().endsWith('/recipes/substitute-worked') && r.status() === 204);
    await yes.click();
    await saved;

    await expect(yes).toHaveAttribute('aria-pressed', 'true');
    await expect(page).toHaveURL(new RegExp(`/recipe/${recipe}/cook#`));
    await expect(page.locator('#vertragen-jetzt')).toBeInViewport();
  });
});

test('Cooking mode: stars given offline are sent later without starting over', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await onLastScreen(page, async id => {
    const stars = page.locator(`#vertragen-jetzt form[action="/recipes/stars"]:has(input[name=personId][value="${id}"])`);
    const four = stars.locator('[data-instant-step="4"]');
    await page.evaluate(() => {
      const w = window as unknown as { renders: number; Blazor: { addEventListener: (e: string, f: () => void) => void } };
      w.renders = 0;
      w.Blazor.addEventListener('enhancedload', () => { w.renders++; });
    });

    await context.setOffline(true);
    await four.click();
    await expect(four).toHaveAttribute('aria-pressed', 'true');
    const saved = page.waitForResponse(r => r.url().endsWith('/recipes/stars') && r.status() === 204);
    await context.setOffline(false);
    await saved;

    await expect.poll(() => page.evaluate(() => localStorage.getItem('dao-outbox'))).toBeNull();
    await page.waitForTimeout(1000); // a re-render would follow at once
    expect(await page.evaluate(() => (window as unknown as { renders: number }).renders)).toBe(0);
    await expect(four).toHaveAttribute('aria-pressed', 'true');
    await expect(page.locator('#vertragen-jetzt')).toBeInViewport();
  });
});
