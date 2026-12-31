import { test, expect, afterPost } from './fixtures';
import { openHeld } from './held-refresh';

// A page that follows a running job or a change elsewhere refreshes itself only while nobody is
// busy on it. The person can still open a sheet while that request is on its way: when it lands,
// the sheet stays open and keeps what they typed and chose (js/app.js, catchingUp).

// The page's own request is held back here, so no service worker may answer it.
test.use({ serviceWorkers: 'block' });
test.beforeEach(({}, info) => { test.skip(info.project.name !== 'handy', 'one screen size is enough'); });

for (const [name, polls] of [['a job on the page', true], ['a change elsewhere', false]] as const) {
  test(`Refresh for ${name} lands while a sheet is open: it stays, with what was typed`, async ({ page }) => {
    const status = polls ? '<p data-autorefresh="500" data-autorefresh-polite></p>' : '';
    const held = await openHeld(page, '/recipe/green-haehnchen-reis', html => html.replace('</main>', `${status}</main>`));
    if (!polls) await held.refresh();
    await held.onItsWay();

    await page.locator('.more-btn').first().click();
    await page.getByTestId('homemade-open').click();
    const sheet = page.locator('#homemade-sheet');
    const other = sheet.locator('input[name=other]');
    await other.fill('Hausbrühe');
    await held.land();

    await expect(sheet).toBeVisible();
    await expect(page.locator('#recipe-more')).toBeHidden();
    await expect(other).toHaveValue('Hausbrühe');
  });
}

test('Refresh lands while a "⋯" menu is open: it stays at its button', async ({ page }) => {
  const held = await openHeld(page, '/design');
  const button = page.locator('[aria-haspopup][popovertarget="ds-more"]');
  await button.evaluate(el => el.scrollIntoView({ block: 'center', behavior: 'instant' }));
  await held.refresh();
  await held.onItsWay();
  await button.click();
  const menu = page.locator('#ds-more');
  await expect.poll(() => menu.evaluate(el => getComputedStyle(el).transform)).toBe('none');
  const before = await menu.boundingBox();
  await held.land();

  await expect(menu).toBeVisible();
  expect(await menu.boundingBox()).toEqual(before);
});

test('Refresh lands on an open filter: the choice tapped last counts', async ({ page }) => {
  const held = await openHeld(page, '/recipes');
  await held.refresh();
  await held.onItsWay();
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  const sheet = page.locator('#filter-sheet');
  for (const choice of ['Alle', 'Passende', 'Alle']) await sheet.locator('.segmented__item', { hasText: choice }).click();
  await held.land();

  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('radio', { name: 'Alle', exact: true })).toBeChecked();
});

test('Refresh lands after a cancelled filter: the choice does not come back', async ({ page }) => {
  const held = await openHeld(page, '/recipes');
  await held.refresh();
  await held.onItsWay();
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  const sheet = page.locator('#filter-sheet');
  await sheet.locator('.segmented__item', { hasText: 'Alle' }).click();
  await page.keyboard.press('Escape');
  await expect(sheet).toBeHidden();
  await held.land();

  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  await expect(sheet.getByRole('radio', { name: 'Passende' })).toBeChecked();
});

for (const how of ['link', 'back'] as const) {
  test(`Text typed while a refresh is on its way stays on its recipe (${how})`, async ({ page }) => {
    const [recipe, other] = ['/recipe/green-haehnchen-reis', '/recipe/yellow-kartoffelstock'];
    // Inside the page, as a tap on a link: a full page load would forget the text anyway.
    const goTo = (path: string) => afterPost(page, () => page.evaluate(href => {
      const link = Object.assign(document.createElement('a'), { href });
      document.querySelector('main')!.append(link);
      link.click();
    }, path));
    await page.goto(other);
    const held = await openHeld(page, recipe, undefined, () => goTo(recipe));
    await held.refresh();
    await held.onItsWay();
    await page.locator('.more-btn').first().click();
    await page.locator('#recipe-more [popovertarget="note-sheet"]').click();
    const note = page.locator('#note-sheet textarea');
    await note.fill('Notiz A');
    await page.keyboard.press('Escape');
    await expect(page.locator('#note-sheet')).toBeHidden();
    if (how === 'link') await goTo(other);
    else await afterPost(page, async () => { await page.evaluate(() => history.back()); });

    await expect(page).toHaveURL(new RegExp(`${other}$`));
    await expect(note).toHaveValue('');
  });
}
