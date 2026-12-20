import { test, expect, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// "Nein" on the cooking mode's last screen leads to the recipe page, where "Wie war's?" opens
// and asks which ingredient it was (the learning step). The cooking mode keeps a plain full post
// for this answer, unlike the instant answers on the recipe page (ADR 0089), so the redirect
// keeps its "#vertragen". Fresh household
// and its own person, so no other spec sees the answer.
test('Cooking mode: "Nein" on the last screen asks which ingredient it was', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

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
    const recipe = 'yellow-kartoffelgratin';
    await page.goto(`/for/choose?person=${encodeURIComponent(id)}&returnUrl=%2Frecipe%2F${recipe}%2Fcook`);
    const lastId = await page.locator('[data-step]').last().getAttribute('id');
    await page.goto(`/recipe/${recipe}/cook#${lastId}`);
    const quick = page.locator(`#vertragen-jetzt form.tried__quick:has(input[name=personId][value="${id}"])`);
    await expect(quick).toBeVisible();
    await expect(quick).not.toHaveAttribute('data-instant');

    await quick.getByRole('button', { name: 'Nein' }).click();

    await expect(page).toHaveURL(new RegExp(`/recipe/${recipe}#vertragen$`));
    const learn = page.locator(`#vertragen form.tried__learn:has(input[name=personId][value="${id}"])`);
    await expect(learn).toBeVisible();
    await expect(learn).toContainText('Lag es an einer dieser Zutaten?');
  } finally {
    await deletePerson(page, id);
  }
});
