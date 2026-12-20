import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The current week opens at today: its past days fold behind one row ("3 Tage vorbei"),
// one tap opens them. On a Monday nothing is past, so the fold is not there at all; a past
// week shows every day without a fold.

test('Week plan: past days of this week fold away and open with one tap', async ({ page }) => {
  await page.goto('/week');
  const today = page.locator('.plan-day--today');
  await expect(today).toBeVisible();
  const fold = page.getByTestId('plan-past');
  const past = await today.evaluate(el => el.closest('[data-testid=plan-past]') === null
    ? document.querySelectorAll('.plan-day--past').length
    : -1);
  expect(past, 'today never sits inside the fold').toBeGreaterThanOrEqual(0);

  if (past === 0) {
    await expect(fold).toHaveCount(0);
    return;
  }

  await expect(fold).not.toHaveAttribute('open', /.*/);
  await expect(fold.locator('.plan-day').first()).toBeHidden();
  const summary = fold.locator('> summary');
  await expect(summary).toHaveText(new RegExp(`${past} Tage? vorbei`));
  await expect(summary).toBeInViewport();

  await summary.click();
  await expect(fold.locator('.plan-day--past')).toHaveCount(past);
  await expect(fold.locator('.plan-day').first()).toBeVisible();
  await expect(today).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Week plan: a past week shows all its days without a fold', async ({ page }) => {
  await page.goto('/week?from=2026-01-05');
  await expect(page.locator('.plan-day')).toHaveCount(7);
  await expect(page.getByTestId('plan-past')).toHaveCount(0);
  await expect(page.locator('.plan-day').first()).toBeVisible();
});
