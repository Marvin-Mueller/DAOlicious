import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "What can I eat?" (docs/features/food-overview.md): from the person page to the overview, its
// tabs, and from a food to the recipe search.

test('The person page leads to the foods, sorted by tab, and a food to its check', async ({ page }) => {
  await page.goto('/profile');
  await page.locator('[data-tour="people-list"] a[href^="/profile/person/"]:not([href$="/new"])').first().click();
  await page.locator('[data-tour="person-foods"]').click();
  await expect(page).toHaveURL(/\/foods$/);
  const tabs = page.locator('.foods__tabs a');
  await expect(tabs).toHaveCount(3);
  await expect(tabs.nth(0)).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('.fold .row__title', { hasText: 'Reis' })).toBeVisible();
  await expectNoHorizontalScroll(page);

  await tabs.nth(2).click();
  await expect(page).toHaveURL(/show=avoid$/);
  await expect(tabs.nth(2)).toHaveAttribute('aria-current', 'page');
  const cream = page.locator('.fold a.row', { hasText: /Sahne|Rahm/ });
  await expect(cream.locator('.row__meta')).toHaveText('Laktose');
  await cream.click();
  await expect(page.locator('#ingredient-check-title')).toContainText(/Sahne|Rahm/);
  // The check answers for the person whose list it was, not for "Today for".
  await expect(page).toHaveURL(/person=/);
  await expect(page.locator('.ingredient-check__people > li')).toHaveCount(1);
  // Another choice under "Today for" gives the question back to the party.
  await expect(page.locator('.home-party input[name="returnUrl"]').first()).not.toHaveValue(/person=/);
});
