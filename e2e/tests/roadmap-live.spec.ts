import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Live" on the roadmap page (ADR 0022): every shipped feature, one native fold per day it
// shipped. The newest day is open; tapping an older day opens it and its list matches the
// count in its summary. Phone only: from desktop width the same column just sits beside
// the others. Live comes from the changelog built into the app, so no GitHub is needed.
test('Roadmap Live: newest day open, an older day opens on tap', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone layout, one column at a time');

  await page.goto('/entwicklung?zeige=live');
  const days = page.locator('#col-live ~ details.roadmap__all');
  expect(await days.count()).toBeGreaterThan(1);

  const newest = days.nth(0);
  await expect(newest).toHaveAttribute('open', '');
  await expect(newest.locator('li').first()).toBeVisible();

  const older = days.nth(1);
  await expect(older).not.toHaveAttribute('open', /.*/);
  await expect(older.locator('li').first()).toBeHidden();
  await older.locator('summary').click();
  await expect(older).toHaveAttribute('open', '');
  await expect(older.locator('li').first()).toBeVisible();
  const count = Number(await older.locator('summary .roadmap__count').textContent());
  await expect(older.locator('li')).toHaveCount(count);

  await expectNoHorizontalScroll(page);
});
