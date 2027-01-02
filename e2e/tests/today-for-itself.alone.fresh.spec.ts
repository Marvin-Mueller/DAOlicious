import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, householdDay } from './fixtures';
import { deletePerson, formPost } from './diary-person';

// "Today for" sets itself from the week plan (docs/features/today-for.md): a visitor joins by
// themselves, and somebody is left out only after a tap. Plans today's dinner, so it runs alone.

const recipe = 'green-haehnchen-reis';

async function newPerson(page: Page, name: string, household: boolean): Promise<string> {
  const post = formPost(page);
  await post('/profile/save', { id: '', name, householdShown: 'true', ...(household ? { household: 'true' } : {}) });
  await page.goto('/');
  await page.locator('.audience__pill').tap();
  return (await page.locator('#audience-label-guest button[name=person]', { hasText: name }).getAttribute('value'))!;
}

/** Plans today's dinner for exactly these people, as a choice by hand would, and forgets the choice again. */
async function planTonight(page: Page, people: string[]): Promise<void> {
  const url = new URL(page.url()).origin;
  await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(people.join(',')), url }]);
  await formPost(page)('/week/plan', { recipeId: recipe, day: householdDay(), meal: 'Dinner' });
  await page.context().clearCookies({ name: 'dao-fuer' });
}

test('"Heute für" follows the plan: a visitor is there, and only a tap leaves somebody out', async ({ page }) => {
  const mark = Date.now() % 100000;
  const ids: string[] = [];
  try {
    ids.push(await newPerson(page, `Robin ${mark}`, true), await newPerson(page, `Mia ${mark}`, false));
    const [robin, mia] = ids;
    const pill = page.locator('.audience__pill');
    const sheet = page.locator('#audience-label-guest');
    const without = page.getByTestId('audience-without');

    await planTonight(page, ['standard', robin, mia]);
    await page.goto('/');
    await expect(pill.locator('.avatar')).toHaveCount(3);
    await expect(without).toHaveCount(0);
    await pill.tap();
    await expect(sheet.getByTestId('audience-why')).toHaveText(`Mia ${mark}: heute eingeplant`);
    await expectNoHorizontalScroll(page);

    await planTonight(page, ['standard']);
    await page.goto('/');
    await expect(pill.locator('.avatar')).toHaveCount(2);
    await expect(without).toHaveText(`Ohne Robin ${mark}?`);
    await expectNoHorizontalScroll(page);
    await without.tap();
    await expect(pill.locator('.avatar')).toHaveCount(1);
    await expect(without).toHaveCount(0);
  } finally {
    await page.context().clearCookies({ name: 'dao-fuer' });
    await page.goto('/week');
    const form = page.locator('form[action="/week/remove"] input[name=id], form[action="/week/remove"] button[name=id]').first();
    if (await form.count() > 0) await formPost(page)('/week/remove', { id: (await form.getAttribute('value'))! });
    for (const id of ids) await deletePerson(page, id);
  }
});
