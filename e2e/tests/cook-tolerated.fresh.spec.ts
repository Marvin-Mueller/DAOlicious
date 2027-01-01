import type { Locator, Page } from '@playwright/test';
import { test, expect, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// The cooking mode's last screen (docs/features/after-cooking.md): "Alles gut" answers with one tap,
// "Nicht ganz" with "Nicht vertragen" leads to the recipe page, where "Wie war's?" opens and asks
// which ingredient it was. Fresh household and its own person per test, so no other spec sees the answers.
const recipe = 'yellow-kartoffelgratin';

// A fresh person on the cooking mode's last screen, deleted afterwards. The only one under "Today
// for", so "Alles gut" leaves no answers of people who stay to the specs after this one.
async function onLastScreen(page: Page, run: (id: string) => Promise<void>) {
  const name = `Koch ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?saved=1/);
  await page.goto('/profile');
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  const id = decodeURIComponent(page.url().split('/').pop()!);
  try {
    await page.goto(`/profile/choose?id=${encodeURIComponent(id)}`);
    await page.goto(`/recipe/${recipe}/cook`);
    const lastId = await page.locator('[data-step]').last().getAttribute('id');
    await page.goto(`/recipe/${recipe}/cook#${lastId}`);
    await run(id);
  } finally {
    await deletePerson(page, id);
  }
}

// What just unfolds takes no focus in its first frame: the key would go to "Nicht ganz" and fold it again.
async function focusOnceOpen(field: Locator) {
  await expect(async () => {
    await field.focus();
    await expect(field).toBeFocused({ timeout: 200 });
  }).toPass();
}

test('Cooking mode: "Nicht vertragen" on the last screen asks which ingredient it was', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await onLastScreen(page, async id => {
    const step = page.locator('.cook-step.is-current');
    await step.getByText('Nicht ganz').click();
    await expect(step.getByRole('button', { name: 'Alles gut' })).toBeHidden();
    const tick = step.locator(`input[name=notTolerated][value="${id}"]`);
    await focusOnceOpen(tick);
    await tick.press('Space');
    await expect(tick).toBeChecked();
    // Folded away, a tick no longer counts.
    await step.getByText('Nicht ganz').click();
    await step.getByText('Nicht ganz').click();
    await expect(tick).not.toBeChecked();
    await focusOnceOpen(tick);
    // Enter is "Fertig", not the hidden "Alles gut".
    await tick.press('Space');
    await tick.press('Enter');

    await expect(page).toHaveURL(new RegExp(`/recipe/${recipe}\\?cooked=\\w+#vertragen$`));
    const learn = page.locator(`#vertragen form.tried__learn:has(input[name=personId][value="${id}"])`);
    await expect(learn).toBeVisible();
    await expect(learn).toContainText('Lag es an einer dieser Zutaten?');
  });
});

test('Cooking mode: one tap on "Alles gut" answers, and "Rückgängig" takes it back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await onLastScreen(page, async id => {
    await page.locator('.cook-step.is-current').getByRole('button', { name: 'Alles gut' }).click();

    const notice = page.locator('.notice', { has: page.locator('[data-cooked]') });
    await expect(notice).toContainText(/Gemerkt für .*Koch/);
    const row = page.locator(`#vertragen .tried__row:has(input[name=personId][value="${id}"])`);
    const quick = page.locator(`#vertragen form.tried__quick:has(input[name=personId][value="${id}"])`);
    await expect(quick).toHaveCount(0);
    await expect(row.locator('.tried__state')).toHaveText('Alles gut');

    await notice.getByRole('button', { name: 'Rückgängig' }).click();
    await expect(quick).toHaveCount(1);
  });
});

test('Cooking mode: "Alles gut" without a connection is sent later', async ({ page, context }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await onLastScreen(page, async id => {
    await context.setOffline(true);
    await page.locator('.cook-step.is-current').getByRole('button', { name: 'Alles gut' }).click();
    await expect(page).toHaveURL(new RegExp(`/recipe/${recipe}$`));
    const saved = page.waitForResponse(r => r.url().endsWith('/recipes/cooked') && r.status() === 204);
    await context.setOffline(false);
    await saved;

    await page.goto(`/recipe/${recipe}`);
    await expect(page.locator(`#vertragen form.tried__quick:has(input[name=personId][value="${id}"])`)).toHaveCount(0);
  });
});
