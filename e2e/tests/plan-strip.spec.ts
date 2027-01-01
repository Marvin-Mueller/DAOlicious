import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, addDays } from './fixtures';

// The week's day strip and the dashed dinner row. Read-only on the shared demo plan: the week
// four weeks ahead is one no other spec plans in.

async function openQuietWeek(page: Page) {
  await page.goto('/week');
  const today = (await page.locator('.plan-day--today .plan-day__add').first().getAttribute('href'))!;
  const from = addDays(new URL(today, page.url()).searchParams.get('day')!, 28);
  await page.goto(`/week?from=${from}`);
}

test('Week plan: a chip in the day strip jumps to its day', async ({ page }) => {
  await openQuietWeek(page);

  const sunday = page.locator('.plan-strip__day').last();
  const target = page.locator('.plan-day__title').last();
  await expect(page.locator('.plan-strip__day[aria-current]')).toHaveCount(0);
  await sunday.click();
  await expect(page).toHaveURL(new RegExp(`from=.*#${await target.getAttribute('id')}$`));
  await expect(target).toBeInViewport({ ratio: 1 });
  await expectNoHorizontalScroll(page);
});

test('Week plan: the chip of a past day opens the fold at that day', async ({ page }, info) => {
  await page.goto('/week');
  const fold = page.getByTestId('plan-past');
  test.skip(await fold.count() === 0, 'on a Monday nothing is past');

  await expect(fold.locator('.plan-day').first()).toBeHidden();
  await page.locator('.plan-strip__day').first().click();
  await expect(fold).toHaveAttribute('open', /.*/);
  const title = fold.locator('.plan-day__title').first();
  await expect(title).toBeInViewport({ ratio: 1 });
  // On a phone the page is long enough to bring the day right under the top bar.
  if (info.project.name === 'handy') {
    await expect.poll(async () => (await title.boundingBox())!.y).toBeLessThan(120);
  }
});

test('Week plan: "+ Abendessen" offers fitting dishes and leads to the recipe list for that evening', async ({ page }) => {
  await openQuietWeek(page);

  const dinner = page.locator('.plan-day__dinner').first();
  await expect(dinner).toHaveText('Abendessen');
  await dinner.click();
  const sheet = page.locator('.plan-day-add:popover-open');
  await expect(sheet.locator('.plan-dish').first()).toBeVisible();
  await expect(sheet.locator('.plan-dish')).toHaveCount(3);
  await expectNoHorizontalScroll(page);
  await sheet.locator('.plan-day__add').click();
  await expect(page.locator('.plan-pick')).toBeVisible();
  await expect(page.locator('.plan-pick')).toContainText('Abendessen');
});
