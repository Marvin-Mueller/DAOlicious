import type { Page } from '@playwright/test';
import { test, expect } from './fixtures';

// A page that follows a running job or a change elsewhere refreshes itself only while nobody is
// busy on it. The person can still open a sheet while that request is on its way: when it lands,
// the sheet stays open and keeps what they typed and chose (js/app.js, catchingUp).

// The page's own request is held back here, so no service worker may answer it.
test.use({ serviceWorkers: 'block' });
test.beforeEach(({}, info) => { test.skip(info.project.name !== 'handy', 'one screen size is enough'); });

type AppWindow = {
  dao: { refresh: () => void };
  Blazor: { addEventListener: (event: string, listener: () => void) => void };
  __landed?: Promise<void>;
};

// Opens the page and holds back every later request for it until land().
async function openHeld(page: Page, path: string, edit = (html: string) => html) {
  let release = () => {};
  const released = new Promise<void>(resolve => { release = resolve; });
  let requests = 0;
  await page.route(url => url.pathname === path, async route => {
    const response = await route.fetch();
    if (++requests === 1) {
      await route.fulfill({ response, body: edit(await response.text()) });
      return;
    }
    await released;
    await route.fulfill({ response });
  });
  await page.goto(path);
  return {
    refresh: () => page.evaluate(() => { (window as unknown as AppWindow).dao.refresh(); }),
    onItsWay: () => expect.poll(() => requests).toBe(2),
    land: async () => {
      // The listener has to be there before the answer: it can land within milliseconds.
      await page.evaluate(() => {
        const w = window as unknown as AppWindow;
        w.__landed = new Promise<void>(resolve => {
          w.Blazor.addEventListener('enhancedload', () => setTimeout(resolve, 0));
        });
      });
      release();
      await page.evaluate(() => (window as unknown as AppWindow).__landed);
    },
  };
}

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
  const held = await openHeld(page, '/');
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
  const held = await openHeld(page, '/');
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
