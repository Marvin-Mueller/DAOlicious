import { readFile, rm, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { deletePerson, formPost } from './diary-person';

// "Today for" sets itself from the week plan (docs/features/today-for.md): a visitor joins by
// themselves, and somebody is left out only after a tap. Plans today's dinner, so it runs alone.

const recipe = 'green-haehnchen-reis';

/** The day "Today for" is on: until four in the morning it is still yesterday evening's. */
const kitchenDay = (): string =>
  new Date(Date.now() - 4 * 60 * 60 * 1000).toLocaleDateString('sv-SE', { timeZone: 'Europe/Zurich' });

async function newPerson(page: Page, name: string, household: boolean): Promise<string> {
  const post = formPost(page);
  await post('/profile/save', { id: '', name, householdShown: 'true', ...(household ? { household: 'true' } : {}) });
  await page.goto('/');
  await page.locator('.audience__pill').tap();
  return (await page.locator('#audience-label-guest button[name=person]', { hasText: name }).getAttribute('value'))!;
}

const planFile = (): string => join(process.env.E2E_FRESH_DATA!, 'meal-plan.json');

/** Tonight's dinner for exactly these people. Written to the plan itself: after midnight the page no longer plans last night. */
async function planTonight(people: string[]): Promise<void> {
  await writeFile(planFile(), JSON.stringify([
    { id: 'e2e-tonight', day: kitchenDay(), meal: 'Dinner', recipeId: recipe, recipeTitle: 'Hähnchen', audienceKey: people.join(',') },
  ]));
}

test('"Heute für" follows the plan: a visitor is there, and only a tap leaves somebody out', async ({ page }) => {
  const mark = Date.now() % 100000;
  const ids: string[] = [];
  const before = await readFile(planFile(), 'utf8').catch(() => null);
  try {
    ids.push(await newPerson(page, `Robin ${mark}`, true), await newPerson(page, `Mia ${mark}`, false));
    const [robin, mia] = ids;
    const pill = page.locator('.audience__pill');
    const sheet = page.locator('#audience-label-guest');
    const without = page.getByTestId('audience-without');

    await planTonight(['standard', robin, mia]);
    await page.goto('/');
    await expect(pill.locator('.avatar')).toHaveCount(3);
    await expect(without).toHaveCount(0);
    await pill.tap();
    await expect(sheet.getByTestId('audience-why')).toHaveText(`Mia ${mark}: heute eingeplant`);
    await expectNoHorizontalScroll(page);

    await planTonight(['standard']);
    await page.goto('/');
    await expect(pill.locator('.avatar')).toHaveCount(2);
    await expect(without).toHaveText(`Ohne Robin ${mark}?`);
    await expectNoHorizontalScroll(page);
    await without.tap();
    await expect(pill.locator('.avatar')).toHaveCount(1);
    await expect(without).toHaveCount(0);
  } finally {
    await page.context().clearCookies({ name: 'dao-fuer' });
    if (before === null) await rm(planFile(), { force: true });
    else await writeFile(planFile(), before);
    for (const id of ids) await deletePerson(page, id);
  }
});
