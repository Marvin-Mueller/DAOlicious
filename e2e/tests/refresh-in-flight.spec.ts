import { test, expect } from './fixtures';

// A page that follows a running job or a change elsewhere refreshes itself only while nobody is
// busy on it. The person can still open a sheet while that request is on its way: when it lands,
// the sheet stays open and keeps what they typed and chose (js/app.js, catchingUp).
const recipe = '/recipe/green-haehnchen-reis';

// The page's own request is held back here, so no service worker may answer it.
test.use({ serviceWorkers: 'block' });

for (const [name, polls] of [['a job on the page', true], ['a change elsewhere', false]] as const) {
  test(`Refresh for ${name} lands while a sheet is open: it stays, with what was typed`, async ({ page }, info) => {
    test.skip(info.project.name !== 'handy', 'one screen size is enough');
    let release = () => {};
    const released = new Promise<void>(resolve => { release = resolve; });
    let requests = 0;
    await page.route(url => url.pathname === recipe, async route => {
      const response = await route.fetch();
      requests++;
      if (requests > 1) {
        await released;
        await route.fulfill({ response });
        return;
      }
      const status = polls ? '<p data-autorefresh="500" data-autorefresh-polite></p>' : '';
      await route.fulfill({ response, body: (await response.text()).replace('</main>', `${status}</main>`) });
    });

    await page.goto(recipe);
    if (!polls) await page.evaluate(() => { (window as unknown as { dao: { refresh: () => void } }).dao.refresh(); });
    await expect.poll(() => requests).toBe(2);

    await page.locator('.more-btn').first().click();
    await page.getByTestId('homemade-open').click();
    const sheet = page.locator('#homemade-sheet');
    const other = sheet.locator('input[name=other]');
    await other.fill('Hausbrühe');
    const landed = page.evaluate(() => new Promise<void>(resolve => {
      (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
        .Blazor.addEventListener('enhancedload', () => setTimeout(resolve, 0));
    }));
    release();
    await landed;

    await expect(sheet).toBeVisible();
    await expect(page.locator('#recipe-more')).toBeHidden();
    await expect(other).toHaveValue('Hausbrühe');
  });
}
