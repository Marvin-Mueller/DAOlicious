import { test, expect, expectNoHorizontalScroll, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// The row for all people carries the pill's words; plain "Alle" means all recipes in the
// recipe list's filter. Fresh household, so nobody else adds people meanwhile.
test('"Heute für": everyone together is called the same in the sheet and on the pill', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const name = `Robin ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  await form.locator('input[name=name]').fill(name);
  // In the household: a visitor is not part of "everyone", and one person alone has no such row.
  await expect(form.locator('input[name=household]')).toBeChecked();
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile(\?|$)/);
  await page.goto('/profile');
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  await expect(page).toHaveURL(/\/profile\/person\/(?!new)/);
  const id = decodeURIComponent(page.url().split('/').pop()!);

  try {
    await page.goto('/recipes');
    const pill = page.locator('.audience__pill').first();
    await pill.click();
    const everyone = page.locator('#audience-label-guest').getByRole('button', { name: 'Alle zusammen' });
    await everyone.click();
    await expect(everyone).toHaveAttribute('aria-pressed', 'true');
    await expect(pill).toContainText('Alle zusammen');
    await expectNoHorizontalScroll(page);
  } finally {
    await deletePerson(page, id);
  }
});
