import { test, expect, afterPost } from './fixtures';
import type { Page } from '@playwright/test';
import { deletePerson, ownPerson } from './diary-person';

// Cooking together (docs/features/cooking-together.md): two phones, one recipe. Each walks through
// its own steps, and what one does shows on the other without a tap. Runs alone: it is one
// cooking per household, and every tap raises the household's stamp.
test.use({ live: true });

const recipe = 'red-shakshuka';
const text = (page: Page) => page.locator('.cook-step.is-current .cook-step__text');
const bar = (page: Page) => page.locator('[data-together-bar]');
const next = (page: Page) => page.locator('.cook-step.is-current .cook-step__nav .btn--primary').click();

test('Two phones share the steps of one recipe', async ({ page, browser }, info) => {
  const stove = await ownPerson(page, `Herd ${Date.now() % 100000}`);
  const beside = await ownPerson(page, `Brett ${Date.now() % 100000}`);
  const context = await browser.newContext(info.project.use);
  const other = await context.newPage();
  try {
    await other.goto(`/recipe/${recipe}/cook`);
    await page.goto(`/recipe/${recipe}/cook`);
    await page.locator('[popovertarget="cook-pair-sheet"]').first().click();
    await page.locator(`#cook-pair-sheet label:has(input[name=stove][value="${stove.personId}"])`).click();
    await page.locator(`#cook-pair-sheet label:has(input[name=beside][value="${beside.personId}"])`).click();
    await afterPost(page, () => page.locator('#cook-pair-sheet .btn--primary').click());

    // The other phone has the recipe open and joins by itself; nobody is signed in, so both are asked.
    await afterPost(other, () => other.locator(`[data-together-ask] button[value="${beside.personId}"]`).click());
    await afterPost(page, () => page.locator(`[data-together-ask] button[value="${stove.personId}"]`).click());

    await next(page);
    await next(other);
    await expect(text(other)).toContainText('Zwiebel schälen');
    await expect(text(page)).toContainText('Öl in einer weiten Pfanne');
    await expect(bar(page)).toContainText('Warte auf Brett');

    // Reloaded, or left and opened again from the list: on at the own next step.
    await page.reload();
    await expect(text(page)).toContainText('Öl in einer weiten Pfanne');
    await next(page);
    await expect(text(page)).toContainText('Tomaten vierteln');
    await page.reload();
    await expect(text(page)).toContainText('Tomaten vierteln');
    await page.goto('/');
    await page.getByTestId('cook-join').click();
    await expect(text(page)).toContainText('Tomaten vierteln');

    // Chopped: the stove no longer waits, and the other one is offered a later step.
    await next(other);
    await expect(bar(page)).not.toContainText('Warte auf');
    await expect(other.locator('[data-together-rest]')).toBeVisible();
    await other.locator('[data-together-take]').click();
    await expect(other.locator('[data-together-rest]')).toBeHidden();
    await expect(bar(page)).toContainText('Brett');

    // Without a connection the tap waits on the phone and goes out once it is back.
    await context.setOffline(true);
    await next(other);
    await expect(bar(other)).toContainText('Keine Verbindung');
    await context.setOffline(false);
    await bar(page).click();
    await expect(page.locator('[data-together-row].is-done')).toHaveCount(3);
    await page.keyboard.press('Escape');

    // A step handed over in the list goes to the other phone; ended on one, both cook alone again.
    await bar(page).click();
    await page.locator('[data-together-give="7"]').click();
    await expect(page.locator('[data-together-give="7"]')).toContainText('Brett');
    await afterPost(page, () => page.locator('#cook-steps-sheet form[action="/cook-together/end"] button').click());
    await expect(bar(page)).toHaveCount(0);
    await expect(bar(other)).toHaveCount(0);
    await expect(text(other)).toBeVisible(); // still at its step, not back at the start
  } finally {
    await context.close();
    await deletePerson(page, stove.personId);
    await deletePerson(page, beside.personId);
  }
});
