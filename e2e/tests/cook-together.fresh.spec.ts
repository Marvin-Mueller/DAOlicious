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
// The sentence carries the amounts, and they follow "Today for": only the words around them count.
const onion = /Zwiebel (\(.+?\) )?schälen/;
const oil = /Öl (\(.+?\) )?in einer weiten Pfanne/;
const tomatoes = /Tomaten (\(.+?\) )?vierteln/;
const next = (page: Page) => page.locator('.cook-step.is-current .cook-step__nav .btn--primary').click();
const back = (page: Page) => page.locator('.cook-step.is-current .cook-step__nav .btn--secondary').click();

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
    // One person picked for both parts: the two swap.
    const picked = (part: string, id: string) => page.locator(`#cook-pair-sheet input[name=${part}][value="${id}"]`);
    await page.locator(`#cook-pair-sheet label:has(input[name=stove][value="${beside.personId}"])`).click();
    await expect(picked('beside', beside.personId)).not.toBeChecked();
    await page.locator(`#cook-pair-sheet label:has(input[name=stove][value="${stove.personId}"])`).click();
    await page.locator(`#cook-pair-sheet label:has(input[name=beside][value="${beside.personId}"])`).click();
    await expect(picked('stove', stove.personId)).toBeChecked();
    await afterPost(page, () => page.locator('#cook-pair-sheet .btn--primary').click());

    // The other phone has the recipe open and joins by itself; nobody is signed in, so both are asked.
    await afterPost(other, () => other.locator(`[data-together-ask] button[value="${beside.personId}"]`).click());
    await afterPost(page, () => page.locator(`[data-together-ask] button[value="${stove.personId}"]`).click());

    await next(page);
    await next(other);
    await expect(text(other)).toContainText(onion);
    await expect(text(page)).toContainText(oil);
    await expect(bar(page)).toContainText('Warte auf Brett');

    // Reloaded, or left and opened again from the list: on at the own next step.
    await page.reload();
    await expect(text(page)).toContainText(oil);
    await next(page);
    await expect(text(page)).toContainText(tomatoes);
    await page.reload();
    await expect(text(page)).toContainText(tomatoes);
    await page.goto('/');
    await page.getByTestId('cook-join').click();
    await expect(text(page)).toContainText(tomatoes);

    // "Zurück" opens the done step again, for both.
    await back(page);
    await expect(text(page)).toContainText(oil);
    await expect(bar(other)).toContainText(oil);
    await next(page);
    await expect(text(page)).toContainText(tomatoes);

    // Chopped: the stove no longer waits, and the other one is offered a later step.
    await next(other);
    await expect(bar(page)).not.toContainText('Warte auf');
    await expect(other.locator('[data-together-rest]')).toBeVisible();
    await other.locator('[data-together-back]').click();
    await expect(text(other)).toContainText(onion);
    await expect(bar(page)).toContainText(onion);
    await next(other);
    await expect(other.locator('[data-together-rest]')).toBeVisible();
    // The own name, already chosen for this phone: nothing changes, also right after a reload.
    await other.reload();
    await bar(other).click();
    await afterPost(other, () => other.locator(`#cook-steps-sheet button[name=person][value="${beside.personId}"]`).click());
    await other.keyboard.press('Escape');
    await expect(other.locator('[data-together-rest]')).toBeVisible();
    await other.locator('[data-together-take]').click();
    await expect(other.locator('[data-together-rest]')).toBeHidden();
    await expect(bar(page)).toContainText('Brett');

    // The other person picks up this phone: their step and their line, without a reload.
    await bar(page).click();
    await afterPost(page, () => page.locator(`#cook-steps-sheet button[name=person][value="${beside.personId}"]`).click());
    await expect(text(page)).toContainText('Alles kräftig würzen');
    await expect(bar(page)).toContainText('Herd');
    await expect(bar(page)).toContainText(tomatoes);
    if (!await page.locator('#cook-steps-sheet').isVisible()) await bar(page).click();
    await afterPost(page, () => page.locator(`#cook-steps-sheet button[name=person][value="${stove.personId}"]`).click());
    await expect(text(page)).toContainText(tomatoes);
    await expect(bar(page)).toContainText('Brett');
    await page.keyboard.press('Escape');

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
    for (const phone of [page, other]) await expect(phone).toHaveURL(/[?&]ended=\d+/); // the end counts for the same party
  } finally {
    await context.close();
    await deletePerson(page, stove.personId);
    await deletePerson(page, beside.personId);
  }
});
