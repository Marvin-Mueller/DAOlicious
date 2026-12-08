import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { deletePerson } from './diary-person';

// Children's portions (docs/plans/kids.md, wish 26b): a new person outside the household gets the age
// group "1 to 3 years"; the person page names the share, and a recipe cooked for everyone
// says "… und 1 Kind". Fresh household, so the shared demo people stay as they are.
test('Person: a toddler counts as half a portion on the recipe page', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  // A unique name, so a retry does not find the person of the first try.
  const name = `Kind ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  const form = page.locator('form[action="/profile/speichern"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await form.locator('select[name=ageGroup]').selectOption('Toddler');
  await expectNoHorizontalScroll(page);
  await form.locator('.person-form__footer button[type=submit]').click();
  await expect(page).toHaveURL(/\/profile(\?|$)/);

  await page.goto('/profile');
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  await expect(page.locator('select[name=ageGroup]')).toHaveValue('Toddler');
  await expect(page.getByTestId('person-age-share')).toContainText('die Hälfte einer Erwachsenenportion');

  // "Today for" the household plus the toddler (as a chip would add them).
  const id = page.url().split('/').pop()!;
  try {
    await page.goto(`/fuer/waehlen?person=${id}&returnUrl=%2Frecipe%2Fyellow-kartoffelgratin`);
    await expect(page.locator('.portions__for')).toContainText(/und 1 Kind/);
  } finally {
    await deletePerson(page, decodeURIComponent(id));
  }
});
