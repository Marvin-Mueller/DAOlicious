import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Filters that show what they find (docs/features/filter-counts.md): every choice in
// the sheet counts what it leaves, the button counts live, reset clears in place, the order is
// picked above the list, and the search row slides away while scrolling down.

test('Filter sheet: live counts, reset in place, then show', async ({ page }) => {
  await page.goto('/recipes?showRed=true');
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  const sheet = page.locator('#filter-sheet');
  const apply = sheet.locator('[data-filter-apply]');
  // Other specs add and delete demo recipes in parallel: compare the button with the chips,
  // not with fixed numbers.
  const shows = async (key: string) =>
    expect(apply).toHaveText(new RegExp(`^${await sheet.locator(`[data-count="${key}"]`).textContent()} Rezepte? anzeigen$`));
  await shows('diet=');

  await sheet.locator('label.chip', { hasText: 'Vegetarisch' }).click();
  await shows('diet=vegetarisch');
  // A choice that leaves nothing steps back, every other one does not. Which choices are empty
  // depends on the recipes the other specs added (a vegan one, say), so read it off the chips.
  await expect.poll(() => sheet.locator('label.chip').evaluateAll(chips => chips
    .filter(c => c.classList.contains('is-none')
      !== (c.querySelector('[data-count]')?.textContent?.trim() === '0' && !c.querySelector('input')?.checked))
    .map(c => c.textContent?.trim()))).toEqual([]);
  await expect(sheet).toBeVisible();
  await expectNoHorizontalScroll(page);

  await sheet.locator('[data-filter-reset]').click();
  await expect(sheet).toBeVisible();
  await expect(sheet.locator('input[name="diet"][value=""]')).toBeChecked();
  // Nothing loads on reset: the list behind the sheet is not dimmed as if it were (js/calm-loading.js).
  await expect(page.locator('.recipe-list')).not.toHaveAttribute('data-stale', '');
  await shows('diet=');

  await sheet.locator('label.chip', { hasText: 'bis 30 Min.' }).click();
  await shows('time=30');
  await apply.click();
  await expect(page).toHaveURL(/time=30/);
  await expect(page.locator('.active-filters a', { hasText: 'bis 30 Min.' })).toBeVisible();
});

test('Order above the list, kept by search and filters', async ({ page }) => {
  await page.goto('/recipes?showRed=true');
  await page.locator('.list-tools__sort').click();
  const sorts = page.locator('#sort-sheet');
  await expect(sorts).toBeVisible();
  await sorts.locator('a', { hasText: 'Schnellste zuerst' }).click();
  await expect(page).toHaveURL(/sort=zeit/);
  await expect(sorts).toBeHidden();
  await expect(page.locator('.list-tools__sort')).toContainText('Schnellste zuerst');
  // The cards glide first (filter-reflow.spec.ts). A tap that has to be repeated scrolls the page
  // in between, and scrolling down hides the search row with its filter button.
  await expect.poll(() => page.evaluate(() => document.documentElement.matches(':active-view-transition'))).toBe(false);

  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  await page.locator('#filter-sheet label.chip', { hasText: 'Vegetarisch' }).click();
  await page.locator('#filter-sheet [data-filter-apply]').click();
  await expect(page).toHaveURL(/diet=vegetarisch/);
  await expect(page).toHaveURL(/sort=zeit/);
});

test('The search row slides away on the way down and comes back on the way up', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'phone only: the list must be longer than the screen');
  await page.goto('/recipes?showRed=true');
  const finder = page.locator('form.finder');
  await page.mouse.wheel(0, 700);
  await expect(finder).toHaveClass(/finder--away/);
  await page.mouse.wheel(0, -120);
  await expect(finder).not.toHaveClass(/finder--away/);
  await expect(finder.locator('.search__input')).toBeInViewport();
});

test('Cancelling the filter sheet puts "Zeigen" back, so the search does not take it along', async ({ page }) => {
  await page.goto('/recipes');
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  const sheet = page.locator('#filter-sheet');
  await sheet.locator('label.segmented__item', { hasText: 'Alle' }).click();
  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(sheet).toBeHidden();
  await expect(sheet.locator('input[name="showRed"][value=""]')).toBeChecked();
  const search = page.locator('form[data-filter-form] input[name="q"]');
  await search.click();
  await search.pressSequentially('reis', { delay: 40 });
  await expect(page).toHaveURL(/q=reis/);
  expect(page.url()).not.toContain('showRed');
});
