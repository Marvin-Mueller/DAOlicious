import { test, expect, expectNoHorizontalScroll, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// Someone with an intolerance is added from the "Today for" sheet through "+ Person": their own
// page, then back to where the reader was, with them at the table. The sheet itself has no form.
test('"Heute für": "+ Person" brings a new person straight to the table', async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);
  const name = `Zoe ${Date.now() % 100000}`;
  let id: string | undefined;
  try {
    await page.goto('/?sort=zeit');
    const pill = page.locator('.audience__pill').first();
    const sheet = page.locator('#audience-label-guest');
    await pill.tap();
    await expect(sheet).toBeVisible();
    await expect(sheet.locator('details, .switch')).toHaveCount(0);
    await sheet.getByRole('link', { name: 'Person hinzufügen' }).tap();

    await expect(page).toHaveURL(/\/profile\/person\/new\?today=1/);
    await expect(page.locator('.back-link')).toHaveText('Heute für');
    const form = page.locator('form[action="/profile/save"]');
    await form.locator('input[name=name]').fill(name);
    // Outside the household, as a guest: the other specs' tables stay as they are.
    await form.locator('input[name=household]').uncheck({ force: true });
    await savePerson(page);

    await expect(page).toHaveURL(/\/\?sort=zeit$/);
    await expect(pill).toContainText(name);
    await expect(pill.locator('.avatar')).toHaveCount(2);
    await pill.tap();
    const chosen = sheet.locator('button[name=person]', { hasText: name });
    await expect(chosen).toHaveAttribute('aria-pressed', 'true');
    id = await chosen.getAttribute('value') ?? undefined;
    await expectNoHorizontalScroll(page);
    expect(errors).toEqual([]);
  } finally {
    if (id) await deletePerson(page, id);
  }
});
