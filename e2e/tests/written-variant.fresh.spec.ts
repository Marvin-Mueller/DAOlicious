import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Written adapted version (wish 15c stage 2): the demo mash has one written for lactose-free
// cream. Review it once, take it, see the rewritten step on the page and in cooking mode, and
// stop using it again. Fresh household (its own recipe extras); a retry starts from "not taken".
test('Recipe: a written adapted version is reviewed once, taken and dropped again', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  await page.goto('/recipe/yellow-kartoffelstock');
  const take = page.getByRole('button', { name: 'Übernehmen', exact: true });
  const later = page.locator('.written--declined');
  await expect(take.or(later.locator('summary'))).toBeVisible();
  if (await later.count() > 0) {
    await later.locator('summary').click();
    await later.getByRole('button', { name: 'Doch übernehmen' }).click();
  } else {
    await expect(page.getByRole('heading', { name: 'Neue angepasste Fassung: einmal prüfen' })).toBeVisible();
    await expect(page.locator('.written__change').first()).toBeVisible();
    await expectNoHorizontalScroll(page);
    await take.click();
  }

  // Taken: the page shows the rewritten step, under a quiet line that keeps the reasons.
  const taken = page.locator('.written--answered:not(.written--declined)');
  await expect(taken).toBeVisible();
  await expect(page.locator('ol').getByText('nur lauwarm werden lassen', { exact: false })).toBeVisible();
  await expect(page.getByRole('heading', { name: /einmal prüfen/ })).toHaveCount(0);

  await page.goto('/recipe/yellow-kartoffelstock/kochen');
  await expect(page.getByText('nur lauwarm werden lassen', { exact: false }).first()).toBeAttached();

  // Dropped: back to the derived view; the written version stays one tap away.
  await page.goto('/recipe/yellow-kartoffelstock');
  await taken.locator('summary').click();
  await taken.getByRole('button', { name: 'Diese Fassung nicht mehr verwenden' }).click();
  await expect(later).toBeVisible();
  await expect(page.getByText('nur lauwarm werden lassen', { exact: false })).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});
