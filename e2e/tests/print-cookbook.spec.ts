import { readFileSync } from 'node:fs';
import { test as plain, type Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterInstant, afterPost } from './fixtures';
import { firstLines } from './pdf-text';
import { withSmallPhoto } from './small-photo';

// The printed cookbook (docs/features/printed-cookbook.md): from a heart to a book on paper.
// Favourites and the book are shared server state, so only the phone run changes them.
const privacy = 'Die Druckerei sieht alles im Buch';

/** Puts the heart on a recipe no other spec marks, or takes it off; a failed test may have left it on. */
async function setFavourite(page: Page, on: boolean): Promise<void> {
  const heart = page.locator('form[action="/recipes/favorite"] button');
  await page.goto('/recipe/red-shakshuka');
  await expect(heart).toBeVisible();
  if (await heart.getAttribute('aria-pressed') !== String(on)) await afterInstant(page, () => heart.click());
  await expect(heart).toHaveAttribute('aria-pressed', String(on));
}

/** Orders the book on /cookbook and waits until the ingest has laid it out. */
async function orderBook(page: Page): Promise<void> {
  await page.getByRole('button', { name: 'Als Buch bestellen' }).click();
  await expect(page).toHaveURL(/\/cookbook\/order$/);
  await expect(page.getByTestId('cookbook-bound')).toHaveAttribute('data-state', 'done', { timeout: 60_000 });
}

test('A favourite becomes a cookbook, to keep or to give away', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'one shared cookbook, phone run only');
  test.slow(); // the real ingest lays the book out twice

  await setFavourite(page, true);

  await page.goto('/recipes');
  await expect(page.getByTestId('cookbook-card').locator('.cover-tile')).toBeVisible();
  await expectNoHorizontalScroll(page);
  await page.getByTestId('cookbook-card').click();
  await expect(page.getByRole('heading', { level: 1, name: 'Kochbuch' })).toBeVisible();
  const sheets = page.locator('.menu-sheets').last();
  const shakshuka = page.getByTestId('menu-recipe').filter({ hasText: 'Shakshuka' });
  await expect(shakshuka).toHaveCount(1);
  await expect(page.getByTestId('cookbook-contents')).toContainText('Shakshuka');
  await expect(sheets).toContainText('Kein medizinisches Versprechen');
  await expectNoHorizontalScroll(page);

  // A dark photo is worked on as on a recipe, but the cover keeps its large picture and the name at the bottom.
  const shape = (dark: boolean) => page.getByTestId('cookbook-cover').evaluate((cover, on) => {
    const sheet = cover.cloneNode(true) as HTMLElement;
    sheet.querySelector('.menu-paper__art, .menu-paper__photo')?.remove();
    sheet.className = `menu-paper menu-cover cookbook-cover menu-paper--photo${on ? ' menu-paper--dark' : ''}`;
    const photo = document.createElement('div');
    photo.className = 'menu-paper__photo';
    sheet.prepend(photo);
    cover.after(sheet);
    const main = sheet.querySelector('.menu-paper__main')!;
    const gap = sheet.getBoundingClientRect().bottom - main.getBoundingClientRect().bottom;
    const height = getComputedStyle(photo).maxHeight;
    sheet.remove();
    return { height, gap: Math.round(gap) };
  }, dark);
  const light = await shape(false);
  expect(light.gap).toBe(0);
  expect(await shape(true)).toEqual(light);

  // Too small for a sheet: the drawing takes the photo's place, on the card as on the cover.
  await withSmallPhoto(page, 'red-shakshuka', async () => {
    for (const [path, place] of [['/recipes', 'cookbook-card'], ['/cookbook', 'cookbook-cover']]) {
      await page.goto(path);
      await expect(page.getByTestId(place).locator('.menu-paper__art')).toBeVisible();
      await expect(page.getByTestId(place).locator('.menu-paper__photo')).toHaveCount(0);
    }
  });
  await page.goto('/cookbook');

  // Bound by a printer: the PDF, a warning about what the printer reads, and where to order.
  await orderBook(page);
  await expect(page.getByText(privacy)).toBeVisible();
  await expect(page.getByTestId('cookbook-printer').first()).toBeVisible();
  await expectNoHorizontalScroll(page);
  const download = page.waitForEvent('download');
  await page.getByRole('link', { name: 'PDF laden' }).click();
  expect(readFileSync(await (await download).path()).subarray(0, 5).toString()).toBe('%PDF-');
  await page.goto('/cookbook');

  // A tap on the cover opens what can be changed by hand.
  await page.locator('.menu-sheets--first').click();
  await afterPost(page, () => page.getByText('Zum Verschenken', { exact: true }).click());
  await expect(sheets).not.toContainText('Kein medizinisches Versprechen');

  // The gift replaces the finished book and names nobody's intolerances, so nothing to warn about.
  // Ordered right out of the dedication: the order waits until a slow save of it is through.
  const posts: string[] = [];
  await page.context().route(/\/cookbook\/(save|pdf)$/, async route => {
    const path = new URL(route.request().url()).pathname;
    if (path.endsWith('/save')) await new Promise(done => setTimeout(done, 700));
    posts.push(path);
    await route.continue();
  });
  await page.getByLabel('Widmung').fill('Zum Einzug');
  await orderBook(page);
  await page.context().unroute(/\/cookbook\/(save|pdf)$/);
  expect(posts).toEqual(['/cookbook/save', '/cookbook/pdf']);
  await expect(page.getByTestId('cookbook-printer').first()).toBeVisible();
  await expect(page.getByText(privacy)).toHaveCount(0);
  await page.goto('/cookbook');
  await expect(page.getByTestId('cookbook-cover')).toContainText('Zum Einzug');

  // On paper: cover, contents and at least one recipe, no controls, text clear of the edge.
  const pdf = await page.pdf({ preferCSSPageSize: true });
  expect(pdf.toString('latin1')).not.toContain('cookbook-adjust'); // the tap on the cover is no link on paper
  const lines = firstLines(pdf);
  expect(lines.length).toBeGreaterThanOrEqual(3);
  expect(Math.min(...lines)).toBeGreaterThan(8);
  await page.emulateMedia({ media: 'print' });
  await expect(page.getByLabel('Widmung')).toBeHidden();
  await expect(shakshuka).toBeVisible();
  await page.emulateMedia({ media: 'screen' });

  // Unticked in the sheet, it leaves the book but stays a favourite.
  await page.getByRole('button', { name: /^Rezepte: / }).click();
  const tick = page.getByRole('checkbox', { name: /Shakshuka/ });
  await tick.uncheck();
  await afterPost(page, () => page.locator('#cookbook-recipes').getByRole('button', { name: 'Speichern' }).click());
  await expect(shakshuka).toHaveCount(0);

  // Tidy up.
  await page.getByRole('button', { name: /^Rezepte: / }).click();
  await tick.check();
  await afterPost(page, () => page.locator('#cookbook-recipes').getByRole('button', { name: 'Speichern' }).click());
  await expect(shakshuka).toHaveCount(1);
  await setFavourite(page, false);
});

// Plain test: the browser logs the refused save as a console error, which is the point here.
// In this file because both tests change the one cookbook, and a file runs its tests in turn.
plain('An order whose save failed is off, the next save that works does not send it', async ({ page }, info) => {
  plain.skip(info.project.name !== 'handy', 'one shared cookbook, phone run only');

  await setFavourite(page, true); // a book needs a recipe
  await page.goto('/cookbook');

  let failing = true;
  let orders = 0;
  const posts = /\/cookbook\/(save|pdf)$/;
  await page.context().route(posts, async route => {
    if (route.request().url().endsWith('/pdf')) orders++;
    else if (failing) {
      await new Promise(done => setTimeout(done, 700));
      return route.abort();
    }
    return route.continue();
  });
  await page.locator('.menu-sheets--first').click();
  const dedication = page.getByLabel('Widmung');
  await dedication.fill('Zum Einzugg');
  await page.getByRole('button', { name: 'Als Buch bestellen' }).click();
  await expect(page.getByText('Hat nicht geklappt')).toBeVisible();
  failing = false;
  await afterPost(page, async () => {
    await dedication.fill('Zum Umzug');
    await dedication.blur();
  });
  await expect(page.getByTestId('cookbook-cover')).toContainText('Zum Umzug');
  await expect(page).toHaveURL(/\/cookbook$/);
  expect(orders).toBe(0);
  await page.context().unroute(posts);

  // Tidy up.
  await setFavourite(page, false);
});
