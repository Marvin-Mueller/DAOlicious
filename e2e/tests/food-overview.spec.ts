import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { cookForStandard } from './cook-for';
import { deletePerson, ownPerson } from './diary-person';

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
  await expect(page.locator('.fold .food-tile', { hasText: 'Reis' })).toBeVisible();
  await expect(page.locator('.food-tile', { hasText: 'Reis' }).locator('use')).toHaveAttribute('href', /foods.*#rice$/);
  await expectNoHorizontalScroll(page);

  await tabs.nth(2).click();
  await expect(page).toHaveURL(/show=avoid$/);
  await expect(tabs.nth(2)).toHaveAttribute('aria-current', 'page');
  const cream = page.locator('.fold a.food-tile', { hasText: /Sahne|Rahm/ });
  await expect(cream.locator('.food-tile__note')).toHaveText('Laktose');
  await cream.click();
  await expect(page.locator('#ingredient-check-title')).toContainText(/Sahne|Rahm/);
  // The check answers for the person whose list it was, not for "Today for".
  await expect(page).toHaveURL(/person=/);
  await expect(page.locator('.ingredient-check__people > li')).toHaveCount(1);
});

test('Another choice under "Today for" gives the question back to the party, also for "Ei"', async ({ page }) => {
  await cookForStandard(page);
  const name = `Ei ${Date.now() % 100000}`;
  const { personId } = await ownPerson(page, name, { avoid: 'Egg', householdShown: 'true' });
  try {
    await page.goto('/recipes?q=ei&person=standard');
    const people = page.locator('.ingredient-check__people > li');
    await expect(people).toHaveCount(1);

    await page.locator('.audience__pill').first().click();
    await page.locator('#audience-label-guest').getByRole('button', { name }).click({ timeout: 5000 });
    await expect(page).not.toHaveURL(/person=/);
    await expect(people).toHaveCount(2);
    await expect(people.filter({ hasText: name })).toBeVisible();

    // The plural is what people type.
    await page.goto('/recipes?q=eier');
    await expect(people.filter({ hasText: name })).toBeVisible();
  } finally {
    await deletePerson(page, personId);
  }
});

test('A food without a drawing shows its first letter, never another picture', async ({ page }) => {
  await page.goto('/design');
  const tile = page.locator('.food-tile', { hasText: 'Topinambur' });
  await expect(tile.locator('.food-tile__initial')).toHaveText('T');
  await expect(tile.locator('svg')).toHaveCount(0);
  await expect(page.locator('.food-tile', { hasText: 'Kartoffel' }).locator('.food-tile__initial')).toHaveCount(0);
});
