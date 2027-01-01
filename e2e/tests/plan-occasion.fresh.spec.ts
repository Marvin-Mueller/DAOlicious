import { test, expect, expectNoHorizontalScroll, afterPost, removeMeal } from './fixtures';
import { withSmallPhoto } from './small-photo';
import { firstLines, repeatRows } from './pdf-text';

// Occasions on the week plan (docs/features/occasions.md): "Anlass" names a day's meal with a serving
// time, the dish of that meal shows its course, "Ablauf" opens the timeline counted back from
// the time (or names the dish under "Zeit fehlt"), and removing the occasion keeps the dish.
// Runs in the second household of scripts/e2e.sh (project "handy-fresh"), so the shared week
// plan never shows an occasion.

const recipe = '/recipe/yellow-kartoffelstock';

test('Week plan: an occasion gets a name, a time and a timeline', async ({ page }) => {
  // Plan the dish for today's dinner.
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour="plan"]').click();
  const day = (await page.locator('form[action="/week/plan"] select[name=day] option').first().getAttribute('value'))!;
  await page.locator('form[action="/week/plan"] select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  await page.goto(`/week?from=${day}`);
  const sheet = page.locator(`#occasion-${day}`);
  await afterPost(page, async () => {
    await page.locator(`button[popovertarget="plan-add-${day}"]:is(.plan-day__plus, .plan-day__dinner)`).click();
    await page.locator(`.plan-day__occasion[popovertarget="occasion-${day}"]`).click();
    await expect(sheet).toBeVisible();
    await expectNoHorizontalScroll(page);
    await sheet.getByLabel('Anlass', { exact: true }).fill('Geburtstag');
    await sheet.getByLabel('Essen um').fill('23:30');
    await sheet.locator('label.segmented__item', { hasText: 'Abendessen' }).click();
    await sheet.getByRole('button', { name: 'Speichern' }).click();
  });

  const block = page.getByTestId('plan-occasion');
  await expect(block).toContainText('Geburtstag');
  await expect(block).toContainText('Abendessen');
  await expect(sheet).toBeHidden();
  // freezer.fresh plans the same dish for today's breakfast in parallel: only the dinner one is ours.
  const meal = page.locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
    .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) })
    .filter({ hasNot: page.locator('.plan-meal__slot', { hasText: 'Frühstück' }) });
  await expect(meal.locator('.plan-meal__slot')).toHaveText(/Vorspeise|Hauptgang|Dessert/);

  // The timeline names a start time or says that the dish has no time.
  await block.getByRole('button', { name: 'Ablauf für Geburtstag' }).click();
  const timeline = page.getByTestId('plan-timeline');
  await expect(timeline).toBeVisible();
  await expect(timeline.getByTestId('timeline-line').or(timeline.getByTestId('timeline-missing')).first()).toBeVisible();
  await expectNoHorizontalScroll(page);
  await timeline.getByRole('button', { name: 'Fertig' }).click();
  await expect(timeline).toBeHidden();

  // The menu card opens with the occasion's name and the dish under its course.
  const tile = block.getByRole('link', { name: 'Menükarte für Geburtstag' });
  await expect(tile.locator('.cover-tile')).toContainText('Geburtstag');
  await expect(tile.locator('.cover-tile')).toBeVisible();
  await tile.click();
  await expect(page).toHaveURL(/\/week\/menu\?occasion=/);
  const card = page.getByTestId('menu-cover');
  await expect(card.getByRole('heading', { name: 'Geburtstag' })).toBeVisible();
  await expect(card).toContainText(/Vorspeise|Hauptgang|Dessert/);
  await expect(card).toContainText('Kartoffelstock');
  await expectNoHorizontalScroll(page);

  await page.goto(`/week/menu?from=${day}&to=${day}&show=recipes`);
  // The photo's fade is part of the picture (js/menu-photos.js): its last row is the paper's white.
  // plan-budget.fresh plans a dish with a dark photo for today's lunch in parallel: only ours counts.
  const photo = page.getByTestId('menu-recipe').filter({ hasText: 'Kartoffelstock' }).locator('.menu-paper__photo img').first();
  await expect(photo).toHaveAttribute('src', /^blob:/);
  expect(await photo.evaluate((img: HTMLImageElement) => {
    const canvas = document.createElement('canvas');
    canvas.width = img.naturalWidth;
    canvas.height = 1;
    const pen = canvas.getContext('2d')!;
    pen.drawImage(img, 0, 1 - img.naturalHeight);
    return Math.min(...pen.getImageData(0, 0, canvas.width, 1).data);
  })).toBeGreaterThanOrEqual(253);
  // Many ingredients under a photo run onto a next page, which keeps a margin for the printer.
  const before = firstLines(await page.pdf({ preferCSSPageSize: true }));
  await repeatRows(page, '.menu-paper--photo .menu-recipe__ingredients ul', 8);
  const after = firstLines(await page.pdf({ preferCSSPageSize: true }));
  expect(after.length).toBeGreaterThan(before.length);
  for (const top of after) expect(top).toBeGreaterThan(10);

  // One sentence below the first sheet makes a design in the background; one tap takes it back.
  const look = page.locator('.menu-sheets--first');
  const sentence = page.locator('.menu-own');
  await expectNoHorizontalScroll(page);
  await sentence.getByRole('textbox').fill('Omas 80., Lavendel, schlicht');
  await sentence.getByRole('button', { name: 'Gestalten' }).click();
  const working = page.locator('.menu-own__state');
  await expect(working).toBeVisible();
  // The page asks again every two seconds: neither a sheet nor its text may get lost to that.
  await page.getByRole('button', { name: 'Speichern', exact: true }).first().click();
  const save = page.locator('#menu-save');
  await save.getByLabel('Name').fill('Mein Testmenü');
  await page.waitForTimeout(3000);
  await expect(save).toBeVisible();
  await expect(save.getByLabel('Name')).toHaveValue('Mein Testmenü');
  await expect(working).toBeVisible();
  // Saving while it is made keeps waiting for it.
  await afterPost(page, () => save.getByRole('button', { name: 'Speichern' }).click());
  await expect(look).toHaveClass(/menu-look--lavender/, { timeout: 30_000 });
  await expect(working).toBeHidden();
  await sentence.getByRole('link', { name: 'Rückgängig' }).click();
  await expect(look).not.toHaveClass(/menu-look--lavender/);

  // It stays among the looks, and is deleted where the menu is adjusted.
  await page.locator('.menu-designs__item').filter({ has: page.locator('.menu-look--lavender') }).click();
  await expect(look).toHaveClass(/menu-look--lavender/);
  await look.click();
  const remove = page.locator('#menu-adjust details.confirm');
  await remove.locator('summary').click();
  await afterPost(page, () => remove.getByRole('button', { name: 'Design löschen' }).click());
  await expect(page.locator('.menu-look--lavender')).toHaveCount(0);
  await page.goto(`/week?from=${day}`);

  // Removing the occasion keeps the dish, which shows its meal again.
  await afterPost(page, () => block.getByRole('button', { name: 'Anlass entfernen' }).click());
  await expect(page.getByTestId('plan-occasion')).toHaveCount(0);
  await expect(meal.locator('.plan-meal__slot')).toHaveText('Abendessen');

  // Tidy up.
  await afterPost(page, () => removeMeal(meal));
  await expect(meal).toHaveCount(0);
});

test('Week plan: a day with two dishes at one meal leads to its menu, lunch and dinner alone do not', async ({ page }) => {
  test.slow(); // three dishes planned and a photo changed, each with its own pages
  let day = '';
  const plan = async (dish: string, meal: string) => {
    await page.goto(`/recipe/${dish}`);
    await page.locator('.section-dock [data-tour="plan"]').click();
    const form = page.locator('form[action="/week/plan"]');
    const days = form.locator('select[name=day] option');
    // The last two days belong to the small photos below.
    day = (await days.nth(await days.count() - 3).getAttribute('value'))!;
    await form.locator('select[name=day]').selectOption(day);
    await form.locator('select[name=meal]').selectOption(meal);
    await afterPost(page, () => form.locator('button[type=submit]').click());
    await page.goto(`/week?from=${day}`);
  };
  const block = () => page.locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) });
  const tile = () => block().getByTestId('menu-tile');

  await plan('yellow-kartoffelstock', 'Lunch');
  try {
    await plan('yellow-kartoffelgratin', 'Dinner');
    await expect(block().locator('.plan-meal')).toHaveCount(2);
    await expect(tile()).toHaveCount(0);

    await plan('yellow-pasta-cremefraiche', 'Dinner');
    await expect(block().locator('.plan-meal')).toHaveCount(3);
    await expect(tile()).toHaveAccessibleName(/^Menü für /);
    await expectNoHorizontalScroll(page);
    const sheet = tile().locator('.menu-cover');
    const dishes = await sheet.locator('.menu-item__title').allInnerTexts();
    const drawn = await sheet.locator('.menu-paper__art').count();
    expect(dishes).toHaveLength(3);

    await tile().click();
    await expect(page).toHaveURL(new RegExp(`/week/menu\\?from=${day}&to=${day}`));
    const cover = page.getByTestId('menu-cover');
    await expect(cover.locator('.menu-item__title')).toHaveText(dishes);
    await expect(cover.locator('.menu-paper__art')).toHaveCount(drawn);

    // The first dish's photo is too small for a sheet: tile and menu take the same other one.
    await withSmallPhoto(page, 'yellow-kartoffelstock', async () => {
      await page.goto(`/week?from=${day}`);
      const photo = await tile().locator('.menu-paper__photo img').getAttribute('src');
      expect(photo).toMatch(/kartoffelgratin|pasta/);
      await tile().click();
      await expect(cover.locator('.menu-paper__photo')).toHaveAttribute('data-permanent', photo!);
      await expect(cover.locator('.menu-paper__photo')).toBeVisible();
    });
  } finally {
    await page.goto(`/week?from=${day}`);
    for (let left = await block().locator('.plan-meal').count(); left > 0; left--) {
      await afterPost(page, () => removeMeal(block().locator('.plan-meal').first()));
      await expect(block().locator('.plan-meal')).toHaveCount(left - 1);
    }
  }
});

test.describe('Menu with a small photo', () => {
  test.use({ serviceWorkers: 'block' }); // page.route does not see what a service worker fetches

  for (const [kind, colour] of [['dark', '#140f0c'], ['light', '#e9e2d6']]) {
    test(`a ${kind} one leaves the overview readable and long names off the paper's edge`, async ({ page }) => {
      await page.goto(recipe);
      const photo = Buffer.from((await page.evaluate(fill => {
        const canvas = document.createElement('canvas');
        canvas.width = 600;
        canvas.height = 400;
        const pen = canvas.getContext('2d')!;
        pen.fillStyle = fill;
        pen.fillRect(0, 0, 600, 400);
        return canvas.toDataURL('image/png');
      }, colour)).split(',')[1], 'base64');
      await page.route(/\/recipe-images\/yellow-kartoffelstock\.jpg/, route => route.fulfill({ contentType: 'image/png', body: photo }));

      await page.locator('.section-dock [data-tour="plan"]').click();
      const days = page.locator('form[action="/week/plan"] select[name=day] option');
      const day = (await days.nth(await days.count() - (kind === 'dark' ? 1 : 2)).getAttribute('value'))!;
      await page.locator('form[action="/week/plan"] select[name=day]').selectOption(day);
      await page.locator('form[action="/week/plan"] select[name=meal]').selectOption('Dinner');
      await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

      try {
        await page.goto(`/week/menu?from=${day}&to=${day}&show=menu&show=recipes&design=plain&title=Familienwochenende%20in%20den%20Bergen`);
        const sheet = page.getByTestId('menu-recipe').first();
        await expect(sheet).toHaveClass(/menu-paper--small/);
        await expect(sheet).toHaveClass(kind === 'dark' ? /menu-paper--dark/ : /^(?!.*menu-paper--dark)/);

        // The overview goes without the photo, so its name is dark on white in either case.
        const cover = page.getByTestId('menu-cover');
        await expect(cover).toHaveClass(/menu-paper--bare/);
        await expect(cover.locator('.menu-paper__photo')).toBeHidden();
        expect(await cover.locator('.menu-cover__title').evaluate(el => getComputedStyle(el).color))
          .toBe(await cover.evaluate(el => getComputedStyle(el).color));

        await sheet.locator('.menu-recipe__title').evaluate(el => {
          el.textContent = 'Mediterrane Hähnchen-Gemüse-Pfanne mit Süsskartoffeln, Zucchini und Kokosmilch';
        });
        for (const top of firstLines(await page.pdf({ preferCSSPageSize: true }))) expect(top).toBeGreaterThan(10);
      } finally {
        await page.goto(`/week?from=${day}`);
        await afterPost(page, () => removeMeal(page.locator('.plan-day', { has: page.locator(`a[href*="day=${day}"]`) })
          .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) }).first()));
      }
    });
  }
});
