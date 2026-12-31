import { test, expect, expectNoHorizontalScroll, afterInstant, openPersonSheet, closePersonSheet, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// What the app learned about a person's taste (docs/features/rating.md): five stars for three dishes, two of
// them with potatoes, put potatoes into the sheet "Geschmack". A tap takes them back, another brings them back.
test('Person: a learned taste is taken back and brought back', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const name = `Mag ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile(\?|$)/);
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  await expect(page).toHaveURL(/\/profile\/person\/(?!new)/);
  const id = decodeURIComponent(new URL(page.url()).pathname.split('/').pop()!);
  try {
    await page.goto(`/for/choose?person=${encodeURIComponent(id)}&returnUrl=%2F`); // a tap on their chip: they join "Today for"
    for (const recipe of ['yellow-kartoffelgratin', 'yellow-kartoffelstock', 'green-haehnchen-reis']) {
      await page.goto(`/recipe/${recipe}`);
      await page.locator('#vertragen .fold__summary').click();
      const five = page.locator(`form.star-row:has(input[name=personId][value="${id}"])`).getByRole('button', { name: `5 von 5 Sternen für ${name}` });
      await afterInstant(page, () => five.click());
      await expect(five).toHaveAttribute('aria-pressed', 'true');
    }

    const box = page.locator('input[name=learned][value=kartoffel]');
    const potato = page.locator('.taste-food', { has: box });
    const changed = page.locator('[data-testid=person-row-taste] [data-changed-mark]');

    await page.goto(`/profile/person/${encodeURIComponent(id)}`);
    await openPersonSheet(page, 'taste');
    await expect(page.getByRole('group', { name: 'Schmeckt wahrscheinlich' }).locator(potato)).toBeVisible();
    await expect(box).toBeChecked();
    await expectNoHorizontalScroll(page);
    await potato.click();
    await expect(box).not.toBeChecked();
    await closePersonSheet(page);
    await expect(changed).toBeVisible();
    await savePerson(page);
    await expect(page).toHaveURL(/\/profile\?saved=1/);

    await page.goto(`/profile/person/${encodeURIComponent(id)}`);
    await openPersonSheet(page, 'taste');
    await expect(potato).toBeVisible();
    await expect(box).not.toBeChecked();
    await potato.click();
    await savePerson(page);
    await expect(page).toHaveURL(/\/profile\?saved=1/);

    await page.goto(`/profile/person/${encodeURIComponent(id)}`);
    await openPersonSheet(page, 'taste');
    await expect(box).toBeChecked();
  } finally {
    await deletePerson(page, id);
  }
});
