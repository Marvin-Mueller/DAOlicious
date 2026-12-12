import { test, expect, expectNoHorizontalScroll , savePerson, openPersonSheet } from './fixtures';
import { deletePerson } from './diary-person';

// "Mag es mild" (docs/plans/kids.md point 4, wish 26b stage 3): choosing "1 bis 3 Jahre" switches it on,
// and afterwards the switch on the person page decides. Fresh household, unique name; the
// person is deleted at the end, because other fresh specs count the household's people.
test('Person: likes it mild starts on for a toddler and can be switched off', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const name = `Mild ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  const form = page.locator('form[action="/profile/speichern"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await openPersonSheet(page, 'portion');
  await form.locator('select[name=ageGroup]').selectOption('Toddler');
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile(\?|$)/);

  await page.goto('/profile');
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  await expect(page).toHaveURL(/\/profile\/person\//);
  const id = page.url().split('/').pop()!;
  try {
    await openPersonSheet(page, 'taste');
    const mild = page.getByRole('switch', { name: /Mag es mild/ });
    await mild.scrollIntoViewIfNeeded();
    await expect(mild).toBeChecked();
    await expectNoHorizontalScroll(page);

    // Switch it off like a person would and save: it stays off.
    await page.locator('label[for=mild]').click();
    await expect(mild).not.toBeChecked();
    await savePerson(page);
    await expect(page).toHaveURL(/\/profile(\?|$)/);
    await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
    await openPersonSheet(page, 'taste');
    await expect(page.getByRole('switch', { name: /Mag es mild/ })).not.toBeChecked();
  } finally {
    await deletePerson(page, decodeURIComponent(id));
  }
});
