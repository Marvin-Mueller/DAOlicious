import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterInstant, afterPost } from './fixtures';
import { openHeld } from './held-refresh';

// The cover of the printed cookbook (docs/features/printed-cookbook.md): a gift leaves out the photo of
// a recipe from a printed book, but the cover chosen "For us" has to come back with it.
// Fresh household, because its demo recipes have photos.
const heart = 'form[action="/recipes/favorite"] button';
const favourites = ['yellow-pasta-cremefraiche', 'yellow-kartoffelstock', 'green-haehnchen-reis'];

/** What the photos of the cover show right now, as tiny pictures; empty while one is still being drawn. */
const covers = (page: Page): Promise<string[]> => page.locator('.menu-cover .menu-paper__photo img').evaluateAll(async all => {
  await Promise.all((window as unknown as { dao: { menuPhotos: () => Promise<void>[] } }).dao.menuPhotos());
  return (all as HTMLImageElement[]).map(img => {
    if (!img.complete || !img.src.startsWith('blob:')) return '';
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 6;
    canvas.getContext('2d')!.drawImage(img, 0, 0, 6, 6);
    return canvas.toDataURL();
  });
});

test('A chosen cover comes back after a look at the gift', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await page.goto('/recipe/yellow-pasta-cremefraiche/edit');
  await page.locator('details.recipe-book summary').click();
  await page.locator('details.recipe-book').getByLabel('Buch', { exact: true }).fill('Pasta für alle');
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche$/, { timeout: 60_000 });

  for (const id of favourites) {
    await page.goto(`/recipe/${id}`);
    await afterInstant(page, () => page.locator(heart).click());
    await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true');
  }

  await page.goto('/cookbook');
  await page.locator('.menu-sheets--first').click();
  const cover = page.locator('#cookbook-cover');
  const chosen = cover.locator('option:checked');
  await afterPost(page, async () => { await cover.selectOption({ label: 'Pasta mit Zucchini und Crème fraîche' }); });
  await expect(chosen).toHaveText('Pasta mit Zucchini und Crème fraîche');

  // Every sheet follows each further choice, the large one and the small ones among the looks.
  const pasta = await covers(page);
  expect(pasta.length).toBeGreaterThan(1);
  const other = await cover.locator('option:not(:checked)[value]:not([value=""])').first().getAttribute('value');
  await afterPost(page, async () => { await cover.selectOption(other); });
  await expect.poll(async () => (await covers(page)).filter(p => p === '' || pasta.includes(p))).toEqual([]);
  await afterPost(page, async () => { await cover.selectOption({ label: 'Pasta mit Zucchini und Crème fraîche' }); });
  await expect.poll(() => covers(page)).toEqual(pasta);

  await afterPost(page, () => page.getByText('Zum Verschenken', { exact: true }).click());
  await expect(cover.locator('option')).toHaveCount(2);
  await expect(chosen).not.toHaveText('Pasta mit Zucchini und Crème fraîche');

  await afterPost(page, () => page.getByText('Für uns', { exact: true }).click());
  await expect(chosen).toHaveText('Pasta mit Zucchini und Crème fraîche');

  // Tidy up the favourites; the other fresh specs do not read the book.
  for (const id of favourites) {
    await page.goto(`/recipe/${id}`);
    await afterInstant(page, () => page.locator(heart).click());
    await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'false');
  }
});

// The answer comes from a fixture instead of Claude (scripts/e2e.sh), the job behind it is real.
test('A sentence and an example design the book, and one tap takes each back', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(90_000);
  await page.goto('/recipe/yellow-kartoffelstock');
  await afterInstant(page, () => page.locator(heart).click());
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true');

  await page.goto('/cookbook');
  const sheet = page.locator('.menu-sheets--first');
  const title = page.getByTestId('cookbook-cover').getByRole('heading');
  const before = await title.innerText();
  const undo = page.getByRole('button', { name: 'Rückgängig' });
  const describe = page.getByRole('textbox', { name: 'Kurz beschreiben' });

  for (const send of [
    async () => {
      await describe.fill('Für Oma zum 80., Lavendel');
      await page.getByRole('button', { name: 'Gestalten' }).click();
    },
    () => page.getByRole('button', { name: 'Unsere Sommerrezepte' }).click(),
  ]) {
    await send();
    await expect(title).toHaveText('Hirse-Pfanne mit Pastinake', { timeout: 30_000 });
    await expect(sheet).toHaveClass(/menu-look--lavender/);
    await expectNoHorizontalScroll(page);
    await afterPost(page, () => undo.click());
    await expect(title).toHaveText(before);
    await expect(sheet).not.toHaveClass(/menu-look--lavender/);
    await expect(undo).toHaveCount(0);
  }

  // Tidy up.
  await page.goto('/recipe/yellow-kartoffelstock');
  await afterInstant(page, () => page.locator(heart).click());
  await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'false');
});

test.describe('A change elsewhere', () => {
  // The page's own request is held back here, so no service worker may answer it.
  test.use({ serviceWorkers: 'block' });

  test('lands while the dedication is typed: the text stays', async ({ page }) => {
    await page.goto('/recipe/yellow-kartoffelstock');
    await afterInstant(page, () => page.locator(heart).click());
    await expect(page.locator(heart)).toHaveAttribute('aria-pressed', 'true');

    const held = await openHeld(page, '/cookbook');
    await page.locator('.menu-sheets--first').click();
    const elsewhere = await page.context().newPage();
    const choose = async (purpose: string) => {
      await elsewhere.goto('/cookbook');
      await elsewhere.locator('.menu-sheets--first').click();
      await afterPost(elsewhere, () => elsewhere.getByText(purpose, { exact: true }).click());
    };
    await choose('Zum Verschenken');
    await held.refresh();
    await held.onItsWay();
    const dedication = page.locator('#cookbook-dedication');
    await dedication.pressSequentially('In Liebe');
    await held.land();

    await expect(page.getByRole('radio', { name: 'Zum Verschenken' })).toBeChecked();
    await expect(dedication).toHaveValue('In Liebe');

    // Tidy up.
    await page.close();
    await choose('Für uns');
    await elsewhere.goto('/recipe/yellow-kartoffelstock');
    await afterInstant(elsewhere, () => elsewhere.locator(heart).click());
    await expect(elsewhere.locator(heart)).toHaveAttribute('aria-pressed', 'false');
  });
});
