import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Kids can help (ADR 0045 point 5, wish 26b stage 4): the ingest tags steps without knife,
// heat or raw meat; the cooking mode shows "Kinder können mithelfen" on them only when a child
// is in today's party. The demo gratin's "mix in a bowl" step is tagged. Fresh household, so
// the shared demo people stay as they are.
test('Cooking mode: a child in the party sees the steps kids can help with', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  // Adults only: no tag anywhere.
  await page.goto('/recipe/yellow-kartoffelgratin/kochen');
  await expect(page.locator('[data-kids-help]')).toHaveCount(0);

  // A unique name, so a retry does not find the person of the first try.
  const name = `Kind ${Date.now() % 100000}`;
  await page.goto('/profile/person/neu');
  const form = page.locator('form[action="/profile/speichern"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await form.locator('select[name=ageGroup]').selectOption('School');
  await form.locator('.person-form__footer button[type=submit]').click();
  await expect(page).toHaveURL(/\/profile(\?|$)/);
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  const id = page.url().split('/').pop()!;

  // "Today for" the household plus the child, then cook.
  await page.goto(`/fuer/waehlen?person=${id}&returnUrl=%2Frecipe%2Fyellow-kartoffelgratin%2Fkochen`);
  await expect(page).toHaveURL(/\/kochen/);
  const tagged = page.locator('[data-step]').filter({ has: page.locator('[data-kids-help]') });
  await expect(tagged.first()).toContainText('Schüssel');
  await expect(tagged.first().locator('.step-tag')).toHaveText('Kinder können mithelfen');
  await expect(tagged.first()).toContainText('entscheidest du');
  // The oven and knife steps stay untagged.
  await expect(page.locator('[data-step]', { hasText: 'backen' }).locator('[data-kids-help]')).toHaveCount(0);
  await expect(page.locator('[data-step]', { hasText: 'hobeln' }).locator('[data-kids-help]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});
