import { test, expect, expectNoHorizontalScroll } from './fixtures';

// The help page folds its long groups away; the search still finds everything inside them.
test('Help: the groups are folded, the search opens the ones with a match', async ({ page }) => {
  await page.goto('/help');
  for (const id of ['rundgaenge', 'wissen', 'fragen']) {
    await expect(page.locator(`#${id} > .fold`)).not.toHaveAttribute('open', '');
  }

  const search = page.locator('[data-help-search] input');
  await search.fill('Nickel im Essen');
  await expect(page.locator('#wissen a.row', { hasText: 'Nickel im Essen' })).toBeVisible();
  await expect(page.locator('#rundgaenge')).toBeHidden();

  await search.fill('');
  await expect(page.locator('#wissen > .fold')).not.toHaveAttribute('open', '');
  await expect(page.locator('#rundgaenge')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('News: only the first group of the newest day is open', async ({ page }) => {
  await page.goto('/news');
  await expect(page.locator('.news-day').first().locator('.news-item').first()).toBeVisible();
  await expect(page.locator('.fold[open]')).toHaveCount(0);

  const older = page.locator('.news-day').nth(1);
  await expect(older.locator('.news-item').first()).toBeHidden();
  await older.locator('.fold__summary').click();
  await expect(older.locator('.news-item').first()).toBeVisible();

  // An entry is its title; a tap shows the text.
  const entry = page.locator('.news-day').first().locator('.news-item').first();
  await expect(entry.locator('details p')).toBeHidden();
  await entry.locator('summary').click();
  await expect(entry.locator('details p')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Help: a group name finds its whole group, and the search leaves no group open', async ({ page }) => {
  await page.goto('/help');
  const search = page.locator('[data-help-search] input');
  await search.fill('Rundgang');
  await expect(page.locator('#rundgaenge a[href="/?tour=start"]')).toBeVisible();
  // A name of several words too.
  await search.fill('Häufige Fragen');
  await expect(page.locator('#fragen summary:visible').nth(5)).toBeVisible();
  // Words a row no longer shows still find it.
  await search.fill('Geplant, in Arbeit');
  await expect(page.locator('a[href="/roadmap"]')).toBeVisible();

  // Part of a heading's word does not bring its whole group.
  await search.fill('grund');
  expect(await page.locator('#wissen a.row:visible').count()).toBeLessThan(await page.locator('#wissen a.row').count());

  await search.fill('Histamin');
  await expect(page.locator('#wissen > .fold')).toHaveAttribute('open', '');
  await page.goto('/help');
  await expect(page.locator('#wissen > .fold')).not.toHaveAttribute('open', '');
});

test('A tour step inside a closed fold points at the fold\'s heading', async ({ page }) => {
  // A one-step tour as the news build them, with its target in the closed questions.
  await page.route('**/help?tour=start', async route => {
    const response = await route.fetch();
    const body = (await response.text()).replace(/(<script[^>]*id="dao-tours"[^>]*>)([\s\S]*?)(<\/script>)/, (_, open, json, close) => {
      const data = JSON.parse(json);
      data.tours.start = [{ path: '/help', target: 'apple-health', title: 'Test', text: 'Test' }];
      return open + JSON.stringify(data) + close;
    });
    await route.fulfill({ response, body });
  });
  await page.goto('/help?tour=start');
  const spot = page.locator('.tour-spot');
  await expect(spot).toBeVisible();
  // Frame around the heading: 6 px on every side.
  const heading = page.locator('#fragen > .fold > summary');
  await expect.poll(async () => Math.round((await heading.boundingBox())!.y - (await spot.boundingBox())!.y)).toBe(6);
});

test('A folded row of the recipe stays as left when the version changes', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin');
  const fold = page.locator('.recipe__categories .fold');
  await fold.locator('> summary').click();
  await page.locator('.segmented__item', { hasText: 'Original' }).first().click();
  await expect(fold).toHaveAttribute('open', '');

  await fold.locator('> summary').click();
  await page.locator('.segmented__item', { hasText: 'Angepasst' }).first().click();
  await expect(fold).not.toHaveAttribute('open', '');
});

test('The help page does not jump down while it loads', async ({ page }) => {
  await page.addInitScript(() => {
    const w = window as unknown as { shifted: number };
    w.shifted = 0;
    new PerformanceObserver(list => {
      for (const entry of list.getEntries()) w.shifted += (entry as unknown as { value: number }).value;
    }).observe({ type: 'layout-shift', buffered: true });
  });
  await page.goto('/help', { waitUntil: 'networkidle' });
  await expect(page.locator('[data-help-search] input')).toBeVisible();
  expect(await page.evaluate(() => (window as unknown as { shifted: number }).shifted)).toBe(0);
});

test('Without scripts the help page shows no search it could not run', async ({ browser }) => {
  const context = await browser.newContext({ javaScriptEnabled: false });
  const page = await context.newPage();
  await page.goto('/help');
  await expect(page.locator('#fragen')).toBeVisible();
  await expect(page.locator('[data-help-search]')).toBeHidden();
  await context.close();
});
