import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// An evening from one sentence (docs/plans/evening.md): the sentence becomes a card, one tap plans
// occasion, guests' link and menu, and one undo takes all of it back. Day 23 ahead in the second
// household of scripts/e2e.sh (project "handy-fresh"), where no other spec plans anything.

test('Week plan: one sentence plans an evening with guests, undo takes it back', async ({ page }) => {
  await page.goto('/week');
  await page.locator('button[popovertarget="plan-more"]:visible').first().click();
  await page.locator('[data-tour="plan-evening"]').click();
  const ask = page.locator('#evening-ask');
  await expect(ask).toBeVisible();

  // The card says what was understood before anything is stored.
  await ask.locator('input[name="Sentence"]').fill('In 23 Tagen kommen vier Freunde zum Abendessen um halb acht');
  await afterPost(page, () => ask.locator('.diary-sentence button[type=submit]').click());
  const card = page.locator('[data-testid="evening-card"]');
  await expect(card).toBeVisible();
  await expect(card).toContainText('19:30');
  await expect(card).toContainText('4');
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => card.locator('button[type=submit]').click());
  await expect(page).toHaveURL(/[?&]evening=/);
  const day = new URL(page.url()).searchParams.get('guests')!;
  expect(day).toMatch(/^\d{4}-\d{2}-\d{2}$/);

  // The link shows once, ready to be scanned; behind it the day holds the occasion.
  await expect(page.locator('[data-testid=guest-link]')).toHaveValue(/\/guest\/[A-Za-z0-9_-]{30,}$/);
  await page.locator(`#guests-${day} button[popovertargetaction="hide"]`).first().click();
  const occasion = page.locator('[data-testid="plan-occasion"]');
  await expect(occasion).toContainText('19:30');

  // One undo: occasion and link are gone again.
  await afterPost(page, () => page.locator('form[action="/history/undo"] button[type=submit]').first().click());
  await page.goto(`/week?from=${day}`);
  await expect(page.locator('[data-testid="plan-occasion"]')).toHaveCount(0);
  await expect(page.locator(`#guests-${day} [data-testid=guest-link]`)).toHaveCount(0);
});
