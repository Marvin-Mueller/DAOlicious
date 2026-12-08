import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Our walking order" at the chosen market (scripts/e2e.sh seeds one made-up favourite):
// moving a department in the sheet keeps the sheet open, moves the row and reorders the list.
// The trip and the order are shared server state, so only the phone run taps through it.

const market = 'Quartiermarkt Demo';

test('Walking order: a department moves up and the list follows', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');

  // Two departments on the list: own entries land in "other", a recipe brings produce.
  await page.goto('/recipe/yellow-kartoffelgratin');
  await afterPost(page, () => page.locator('form[action="/einkauf/rezept"] button[type="submit"]').first().click());
  await page.goto('/einkauf');
  const own = `Laufweg-Test ${Date.now()}`;
  await page.locator('#shop-add-name').fill(own);
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());

  // Choose the market for this trip.
  await afterPost(page, () => page.getByRole('button', { name: `Hier einkaufen (${market})` }).click());
  const open = page.getByRole('button', { name: `Laufweg bei ${market} anpassen` });
  await expect(open).toBeVisible();

  const headings = page.locator('.shop-group__title');
  await expect(headings.last()).toHaveText('Weiteres');

  await open.click();
  const sheet = page.locator('#walk-order');
  await expect(sheet).toBeVisible();
  const rows = sheet.locator('.walk-order__row');
  await expect(rows.first()).toHaveAttribute('data-department', 'produce');

  // "Weiteres" is last; nine taps up put it first, the sheet stays open throughout.
  for (let i = 0; i < 9; i++) {
    await afterPost(page, () => sheet.getByRole('button', { name: 'Weiteres nach oben' }).click());
    await expect(sheet).toBeVisible();
  }
  await expect(rows.first()).toHaveAttribute('data-department', 'other');
  await expect(sheet.getByRole('button', { name: 'Weiteres nach oben' })).toBeDisabled();
  await expectNoHorizontalScroll(page);

  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(sheet).toBeHidden();
  await expect(headings.first()).toHaveText('Weiteres');

  // Back to the usual order, then end the trip so other tests see the plain list.
  await open.click();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Übliche Reihenfolge' }).click());
  await expect(rows.first()).toHaveAttribute('data-department', 'produce');
  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(headings.last()).toHaveText('Weiteres');
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await expect(open).toBeHidden();
  // Same market again: the market of the last trip leads the list and says so.
  const again = page.locator('.market__trip').first();
  await expect(again).toHaveText(/^Wieder hier einkaufen/);
  await expect(again).toHaveAccessibleName(`Wieder hier einkaufen (${market})`);
});

// Shopping together (wish 42b, docs/plans/shopping-together.md): in the same file as the walking order, so the two
// never share the trip at the same time (one worker runs a file's tests in order).
test('Shopping together: split by department, give one away, stop', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared trip state, phone run only');

  // A second person to shop with (deleted again at the end).
  await page.goto('/profile/person/neu');
  await page.locator('#name').fill('Kim');
  await page.locator('.person-form__footer button').click();
  await expect(page).toHaveURL(/\/profile\?gespeichert=1/);

  // Two departments on the list, then the market for this trip.
  await page.goto('/recipe/yellow-kartoffelgratin');
  await afterPost(page, () => page.locator('form[action="/einkauf/rezept"] button[type="submit"]').first().click());
  await page.goto('/einkauf');
  await page.locator('#shop-add-name').fill(`Zusammen-Test ${Date.now()}`);
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  await afterPost(page, () => page.getByRole('button', { name: `Hier einkaufen (${market})` }).click());

  // The sheet: pick both people, start.
  await page.getByRole('button', { name: 'Gemeinsam einkaufen' }).click();
  const sheet = page.locator('#together-sheet');
  await expect(sheet).toBeVisible();
  const chips = sheet.locator('label.chip');
  expect(await chips.count()).toBeGreaterThanOrEqual(2);
  for (const chip of await chips.all()) {
    if (!(await chip.locator('input').isChecked())) await chip.click();
  }
  await afterPost(page, () => sheet.getByRole('button', { name: "Los geht's" }).click());

  // Each person walks a stretch of the store; every open department belongs to someone.
  const together = page.locator('.together');
  await expect(together.locator('.together__status')).toHaveText('Ihr kauft gemeinsam ein');
  const parts = together.locator('.together__part');
  expect(await parts.count()).toBeGreaterThanOrEqual(2);
  const headings = await page.locator('.shop-group__title').count();
  await expect(together.locator('.together__dept')).toHaveCount(headings);

  // A tap gives a department to the next person.
  const first = parts.first().locator('.together__dept').first();
  const name = (await first.textContent())!.trim();
  await afterPost(page, () => first.click());
  await expect(parts.nth(1).locator('.together__dept', { hasText: name })).toBeVisible();
  await expect(parts.first().locator('.together__dept', { hasText: name })).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  // Stop, end the trip and remove Kim, so other tests see the plain list and household.
  await afterPost(page, () => together.getByRole('button', { name: 'Beenden' }).click());
  await expect(page.getByRole('button', { name: 'Gemeinsam einkaufen' })).toBeVisible();
  await afterPost(page, () => page.getByRole('button', { name: 'Nicht mehr hier' }).click());
  await page.goto('/profile');
  await page.locator('#leute a.row', { hasText: 'Kim' }).click();
  await page.locator('form[action="/profile/loeschen"] button').click();
  await expect(page).toHaveURL(/\/profile\?geloescht=1/);
});
