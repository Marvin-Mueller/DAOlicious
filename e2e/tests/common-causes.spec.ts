import { test, expect, expectNoHorizontalScroll, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// "What didn't agree with you?": after two "No" answers on recipes that share an ingredient,
// the person page points it out, and one tap notes it under "Does not tolerate it".
// The person does not eat along with everyone and is deleted afterwards: at the shared table,
// refusing cream would take the gratin's swap away from the specs running beside this one.
test('Settings: a cause that keeps coming back in "No" recipes is noted with one tap', async ({ page }, testInfo) => {
  const name = `Ursache ${testInfo.project.name} ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  await page.locator('#name').fill(name);
  await page.locator('form[action="/profile/save"] input[name=household]').uncheck({ force: true });
  await savePerson(page);
  await expect(page).toHaveURL(/saved=1/);
  const href = await page.locator('a[href^="/profile/person/"]', { hasText: name }).getAttribute('href');
  expect(href).toBeTruthy();
  const personPage = href!;
  const id = decodeURIComponent(personPage.split('/').pop()!);

  try {
    // Setup, not the feature: answer "No" for this person on two recipes with cream (the
    // phone run of core-flows edits the gratin in parallel, so only the cream is relied on).
    // Posted like the recipe page's form (the "Today for" chips are shared between the parallel
    // phone and desktop runs, so the quick buttons are not used here).
    for (const recipe of ['yellow-kartoffelgratin', 'yellow-kartoffelstock']) {
      const html = await (await page.request.get(`/recipe/${recipe}`)).text();
      const token = /name="__RequestVerificationToken"[^>]*value="([^"]+)"/.exec(html)?.[1];
      expect(token).toBeTruthy();
      const resp = await page.request.post('/recipes/tolerated', {
        form: { __RequestVerificationToken: token!, recipeId: recipe, personId: id, tolerated: 'false' },
        maxRedirects: 0,
      });
      expect(resp.status()).toBe(302);
    }

    await page.goto(personPage);
    const causes = page.locator('#ursachen');
    await expect(causes).toBeVisible();
    await expectNoHorizontalScroll(page);
    const cream = causes.locator('li', { has: page.locator('input[name="word"][value="sahne"]') });
    await expect(cream).toContainText('2');

    await cream.getByRole('button').click();
    await expect(page).toHaveURL(/cause=sahne/);
    await expect(page.locator('.notice--success')).toBeVisible();
    await expect(page.locator('.notice--success')).toContainText('Sahne');
    await expect(page.locator('#ursachen input[name="word"][value="sahne"]')).toHaveCount(0);
    // "Does not tolerate it" is a chip list since #106.
    await expect(page.locator('[data-chip-input]:has(#notTolerated-input) .chip-input__chip', { hasText: /sahne/i })).toHaveCount(1);
  } finally {
    await deletePerson(page, id);
  }
});
