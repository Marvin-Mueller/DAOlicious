import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// A new household settles in (ADR 0099). It has an app of its own (scripts/e2e.sh) that no other
// spec opens, because "Show everything" cannot be taken back.
test.use({ baseURL: process.env.E2E_NEW_URL ?? 'http://localhost:5244' });

test('A new household starts with the core, and one tap shows everything', async ({ page, context, baseURL }, info) => {
  test.skip(info.project.name !== 'handy', 'one household, so on the phone only');
  const tabs = page.locator('nav.tabbar .nav-item');

  await page.goto('/');
  await expect(tabs).toHaveText(['Heute', 'Rezepte', 'Einkauf']);
  const setup = page.locator('.setup-hint');
  await setup.locator('#setup-name').fill('Kim');
  await afterPost(page, () => setup.getByRole('button', { name: 'Los geht’s' }).click());
  await expect(setup).toHaveCount(0);
  await expect(tabs).toHaveText(['Heute', 'Rezepte', 'Einkauf']);

  // A cooked dish makes the diary ready, but it joins overnight: nothing appears while the app is
  // in use, although the service worker fetches the start page again after every tap.
  await page.goto('/recipe/green-haehnchen-reis');
  await page.waitForFunction(() => navigator.serviceWorker.controller !== null);
  await page.locator('#vertragen > summary, #vertragen summary').first().click();
  await afterPost(page, () => page.locator('#vertragen .tried__quick button[value="true"]').click());
  await page.goto('/recipes');
  await page.waitForTimeout(2500); // longer than renewStart in sw.js waits, plus its fetch
  await expect(tabs).toHaveText(['Heute', 'Rezepte', 'Einkauf']);
  await page.goto('/');

  // The allergy card protects, so it never waits; the diary does.
  await expect(page.locator('[data-tour="nav-eating-out"]')).toBeVisible();
  await expect(page.locator('[data-tour="nav-diary"]')).toHaveCount(0);

  // The shopping page asks for no market and has no empty "At home"; "⋯" reaches both.
  await page.goto('/shopping');
  await expect(page.locator('[data-tour="shop-views"], [data-tour="shop-markets"]')).toHaveCount(0);
  await page.locator('.page-header').getByRole('button', { name: 'Mehr' }).click();
  await expect(page.locator('#shop-more li')).toHaveText(['Zu Hause', 'Märkte']);

  // The score that brings nutrition in can be chosen while nutrition waits.
  await page.goto('/profile');
  await page.locator('a.settings-row, .settings-row a', { hasText: 'Kim' }).first().click();
  await expect(page.getByTestId('person-row-nutrition')).toBeVisible();

  // The symbols grow with the text and wrap; the link around them stays a full tap target.
  const size = page.viewportSize()!;
  await page.setViewportSize({ width: 320, height: size.height });
  for (const text of ['gross', 'sehr-gross']) {
    await context.addCookies([{ name: 'dao-text', value: text, url: baseURL! }]);
    for (const path of ['/', '/profile/areas']) {
      await page.goto(path);
      await expect(page.getByTestId('show-everything')).toBeVisible();
      await expect(page.locator('html')).toHaveAttribute('data-text', /.+/);
      await expectNoHorizontalScroll(page);
    }
  }
  await context.clearCookies({ name: 'dao-text' });
  await page.setViewportSize(size);

  await page.goto('/');
  await expectNoHorizontalScroll(page);
  expect((await page.locator('a.show-everything__parts').boundingBox())!.height).toBeGreaterThanOrEqual(44);
  await afterPost(page, () => page.getByRole('button', { name: 'Alles zeigen' }).click());
  await expect(tabs).toHaveText(['Heute', 'Rezepte', 'Woche', 'Einkauf']);
  await expect(page.locator('[data-tour="nav-diary"]')).toBeVisible();
  await expect(page.getByTestId('show-everything')).toHaveCount(0);
});
