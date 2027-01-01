import { test, expect, expectNoHorizontalScroll, afterPost, addDays, openDone, openSavedRecipe, fillRows, removeMeal, addOwnLine } from './fixtures';
import type { Page } from '@playwright/test';
import { firstLines, repeatRows } from './pdf-text';

// The printer button on the shopping list and the week plan: tapping it opens the print
// dialog (stubbed here), and the print view keeps the lines but drops every control.
// Both lists are shared server state, so only the phone run taps through it.

async function stubPrint(page: Page): Promise<void> {
  await page.evaluate(() => {
    const w = window as unknown as { printed: number; print: () => void };
    w.printed = 0;
    w.print = () => { w.printed++; };
  });
}

const printed = (page: Page) => page.evaluate(() => (window as unknown as { printed: number }).printed);

test('Shopping list: print button opens the dialog, paper shows only the lines', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-plan', 'shared shopping list, phone run only');

  await page.goto('/shopping');
  const own = `Druck-Test ${Date.now()}`;
  await addOwnLine(page, own);

  // Print is a row of the list's "⋯"; it closes the sheet before the dialog opens.
  await page.locator('[aria-haspopup][popovertarget="shop-more"]').click();
  const print = page.getByRole('button', { name: 'Drucken oder als PDF' });
  await expect(print).toBeVisible();
  await expectNoHorizontalScroll(page);
  await stubPrint(page);
  await print.click();
  expect(await printed(page)).toBe(1);
  await expect(page.locator('#shop-more')).not.toBeVisible();

  await expect(page.locator('.shop-item', { hasText: own }).locator('.shop-item__icon')).toBeVisible();
  await page.emulateMedia({ media: 'print' });
  const line = page.locator('.shop-item', { hasText: own });
  await expect(line).toBeVisible();
  await expect(line.locator('.shop-item__icon')).toBeHidden();
  await expect(page.locator('#shop-add-name')).toBeHidden();
  await expect(page.locator('[aria-haspopup][popovertarget="shop-more"]')).toBeHidden();
  await page.emulateMedia({ media: 'screen' });

  // Tidy up: tick the line off and clear the ticked lines.
  await afterPost(page, () => line.click());
  await openDone(page);
  await afterPost(page, () => page.locator('form[action="/shopping/remove-done"] button').click());
  await expect(page.locator('.shop-item', { hasText: own })).toHaveCount(0);
});

test('Week plan: "⋯" leads to the menu, paper shows its sheets without controls', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-plan', 'shared week plan, phone run only');

  await page.goto('/recipe/yellow-kartoffelgratin');
  await page.locator('.section-dock [data-tour="plan"]').click();
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());
  await page.locator('.notice a[href^="/week"]').first().click();
  await expect(page).toHaveURL(/\/week/);
  const week = page.url();

  await page.locator('.page-header').getByRole('button', { name: 'Mehr' }).click();
  await page.locator('#plan-more').getByRole('link', { name: 'Menü drucken' }).click();
  await expect(page.getByRole('heading', { level: 1, name: 'Menü', exact: true })).toBeVisible();
  const cover = page.getByTestId('menu-cover');
  const recipe = page.getByTestId('menu-recipe').filter({ hasText: 'Kartoffelgratin' }).first();
  await expect(cover).toContainText('Kartoffelgratin');
  await expect(recipe).toBeVisible();
  await expect(page.getByTestId('menu-shopping')).toBeVisible();
  await expectNoHorizontalScroll(page);

  // A tap on the first sheet opens what can be changed; the name and the parts apply on change.
  await page.locator('.menu-sheets--first').click();
  await page.getByLabel('Titel').fill('Festessen');
  await page.getByLabel('Titel').blur();
  await expect(cover.getByRole('heading', { name: 'Festessen' })).toBeVisible();
  await page.getByRole('switch', { name: 'Einkaufsliste' }).click();
  await expect(page.getByTestId('menu-shopping')).toHaveCount(0);
  await expect(recipe).toBeVisible();
  await expect(cover.getByRole('heading', { name: 'Festessen' })).toBeVisible();
  await page.getByRole('switch', { name: 'Rezepte' }).click();
  await expect(page.getByTestId('menu-recipe')).toHaveCount(0);
  await page.getByRole('switch', { name: 'Rezepte' }).click();
  await expect(recipe).toBeVisible();

  // A look of its own, and the verdicts off the paper while the substitutes stay.
  const sheets = page.locator('.menu-sheets').last();
  await page.locator('.menu-designs__item').filter({ hasText: 'Sommer' }).click();
  await expect(sheets).toHaveClass(/menu-look--leaf/);
  await expect(page.locator('.menu-sheets--first')).toHaveClass(/menu-sheets--new/);
  await expect(sheets).toContainText('Kein medizinisches Versprechen');
  await page.getByRole('switch', { name: 'Verträglichkeit' }).click();
  await expect(sheets).not.toContainText('Kein medizinisches Versprechen');
  await expect(sheets).toHaveClass(/menu-look--leaf/);
  await expect(recipe).toContainText('statt');

  // A first day after the last one takes the last one along, and back.
  const from = page.getByLabel('Von');
  const to = page.getByLabel('Bis');
  const first = await from.inputValue();
  const later = addDays(await to.inputValue(), 1);
  await from.fill(later);
  await from.blur();
  await expect(to).toHaveValue(later);
  await expect(from).toHaveValue(later);
  await to.fill(first);
  await to.blur();
  await expect(from).toHaveValue(first);
  await expect(to).toHaveValue(first);
  await expect(recipe).toBeVisible();

  const print = page.getByRole('button', { name: 'Drucken oder als PDF' });
  await stubPrint(page);
  await print.click();
  expect(await printed(page)).toBe(1);

  // Printed right after typing, without leaving the field: the paper has the new title.
  await page.evaluate(() => {
    const w = window as unknown as { printed: number; print: () => void };
    w.print = () => { w.printed++; document.body.dataset.printedTitle = document.querySelector('.menu-cover__title')?.textContent ?? ''; };
  });
  await page.getByLabel('Titel').fill('Gleich gedruckt');
  await print.click();
  await expect(page.locator('body')).toHaveAttribute('data-printed-title', 'Gleich gedruckt');
  expect(await printed(page)).toBe(2);

  await page.emulateMedia({ media: 'print' });
  await expect(cover).toBeVisible();
  await expect(recipe).toBeVisible();
  await expect(page.getByLabel('Titel')).toBeHidden();
  await expect(print).toBeHidden();
  await page.emulateMedia({ media: 'screen' });

  // Kept under a name, it can be planned again from its sheet, and deleted. Tapped right after
  // typing a title, the sheet stays open when the page with that title arrives.
  await page.getByLabel('Titel').fill('Frisch getippt');
  await page.getByRole('button', { name: 'Speichern' }).first().click();
  await expect(page.locator('#menu-save').getByLabel('Name')).toHaveValue('Frisch getippt');
  await expect(cover).toContainText('Frisch getippt');
  await expect(page.locator('#menu-save')).toBeVisible();
  await page.locator('#menu-save').getByLabel('Name').fill('Testmenü');
  await afterPost(page, () => page.locator('#menu-save').getByRole('button', { name: 'Speichern' }).click());
  const saved = page.getByTestId('menu-kept');
  await saved.getByRole('button', { name: 'Testmenü einplanen' }).click();
  const sheet = page.locator('.sheet:popover-open');
  await expect(sheet).toContainText('Kartoffelgratin');
  const again = addDays(first, 20);
  await sheet.getByLabel('Erster Tag').fill(again);
  await afterPost(page, () => sheet.getByRole('button', { name: 'Einplanen' }).click());
  await expect(page.locator('.notice', { hasText: 'eingeplant' })).toBeVisible();
  await expect(from).toHaveValue(again);
  await expect(cover.getByRole('heading', { name: 'Testmenü' })).toBeVisible();
  await expect(cover).toContainText('Kartoffelgratin');
  await saved.getByRole('button', { name: 'Testmenü einplanen' }).click();
  await sheet.locator('summary').click();
  await afterPost(page, () => sheet.getByRole('button', { name: 'Menü löschen' }).click());
  await expect(saved.getByText('Testmenü')).toHaveCount(0);

  await page.goto(week);
  // Printed by the browser's own command, the week shows no controls either: only the dates
  // stay on the subtitle line.
  await page.emulateMedia({ media: 'print' });
  await expect(page.locator('.plan-week-nav')).toBeVisible();
  for (const control of await page.locator('.plan-week-nav a, .plan-strip a, .plan-day__plus, .plan-meal__more').all()) await expect(control).toBeHidden();
  await page.emulateMedia({ media: 'screen' });

  // Tidy up: remove both dishes again.
  const meal = page.locator('.plan-meal').filter({ has: page.locator('a[href="/recipe/yellow-kartoffelgratin"]') }).first();
  for (const address of [`/week?from=${again}`, week]) {
    await page.goto(address);
    await afterPost(page, () => removeMeal(meal));
  }
});

test('Menu on paper: a recipe over several pages keeps its margin and prints the disclaimer', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-plan', 'shared week plan, phone run only');
  test.slow();

  await page.goto('/import');
  await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
  const title = `Lange Suppe ${Date.now()}`;
  await page.locator('input[name="Form.Title"]').fill(title);
  await fillRows(page, 'Ingredient', '50 g Haferflocken\n1 l Wasser');
  await fillRows(page, 'Step',
    Array.from({ length: 60 }, (_, i) => `Runde ${i + 1}: Die Haferflocken langsam in das Wasser rühren und warten, bis alles sämig ist.`).join('\n'));
  await page.locator('button[name="Form.Action"][value="save"]').click();
  await openSavedRecipe(page, title);
  const recipe = new URL(page.url()).pathname;

  await page.locator('.section-dock [data-tour="plan"]').click();
  const day = (await page.locator('form[action="/week/plan"] select[name=day] option').last().getAttribute('value'))!;
  await page.locator('form[action="/week/plan"] select[name=day]').selectOption(day);
  await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());

  try {
    await page.goto(`/week/menu?from=${day}&to=${day}&show=menu&show=recipes`);
    await expect(page.getByTestId('menu-recipe').first()).toContainText(title);
    const pages = firstLines(await page.pdf({ preferCSSPageSize: true }));
    // The overview, the recipe's first page and at least one more.
    expect(pages.length).toBeGreaterThan(2);
    for (const top of pages) expect(top).toBeGreaterThan(10);

    // An overview of many days runs over too: its rows repeated, instead of two weeks of dishes planned.
    await repeatRows(page, '.menu-cover__days', 24);
    const longer = firstLines(await page.pdf({ preferCSSPageSize: true }));
    expect(longer.length).toBeGreaterThan(pages.length);
    for (const top of longer) expect(top).toBeGreaterThan(10);

    await page.emulateMedia({ media: 'print' });
    await expect(page.locator('.menu-sheets').getByText('Kein medizinisches Versprechen').filter({ visible: true })).toHaveCount(1);
    await page.emulateMedia({ media: 'screen' });
  } finally {
    await page.goto(`/week?from=${day}`);
    await afterPost(page, () => removeMeal(page.locator('.plan-meal').filter({ has: page.locator(`a[href="${recipe}"]`) }).first()));
  }
});

test.describe('live', () => {
  test.use({ live: true });

  // Safari on the iPhone holds window.print() back while a request is still open, and the
  // shopping list's live stream never ends: the dialog only came up after leaving the page.
  test('Shopping list: printing lets go of the live stream first, and picks it up again after', async ({ page }) => {
    await page.addInitScript(() => {
      const Real = window.EventSource;
      const open: EventSource[] = [];
      (window as unknown as { liveOpen: () => number }).liveOpen = () =>
        open.filter(s => s.readyState !== Real.CLOSED).length;
      window.EventSource = class extends Real {
        constructor(url: string | URL, init?: EventSourceInit) { super(url, init); open.push(this); }
      } as typeof EventSource;
    });
    const liveOpen = () => page.evaluate(() => (window as unknown as { liveOpen: () => number }).liveOpen());

    await page.goto('/shopping');
    // Only a list with something on it can be printed.
    await addOwnLine(page, `Kerzen ${Date.now()}`);
    await expect.poll(liveOpen).toBe(1);

    await page.evaluate(() => {
      const w = window as unknown as { openAtPrint: number; liveOpen: () => number; print: () => void };
      w.openAtPrint = -1;
      w.print = () => { w.openAtPrint = w.liveOpen(); };
    });
    await page.locator('[aria-haspopup][popovertarget="shop-more"]').click();
    await page.getByRole('button', { name: 'Drucken oder als PDF' }).click();
    expect(await page.evaluate(() => (window as unknown as { openAtPrint: number }).openAtPrint)).toBe(0);

    // The dialog is done: the list follows other people's changes again.
    await page.evaluate(() => window.dispatchEvent(new Event('afterprint')));
    await expect.poll(liveOpen).toBe(1);
  });
});

test.describe('Menu while the changed options are still loading', () => {
  test.use({ serviceWorkers: 'block' }); // page.route does not see what a service worker fetches

  test('a name typed into the save sheet stays, and a waiting print is dropped on leaving', async ({ page }, info) => {
    test.skip(info.project.name !== 'handy-plan', 'shared week plan, phone run only');

    await page.goto('/recipe/yellow-kartoffelgratin');
    await page.locator('.section-dock [data-tour="plan"]').click();
    await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());
    await page.locator('.notice a[href^="/week"]').first().click();
    await expect(page).toHaveURL(/\/week/);
    const week = page.url();
    await page.locator('.page-header').getByRole('button', { name: 'Mehr' }).click();
    await page.locator('#plan-more').getByRole('link', { name: 'Menü drucken' }).click();
    const cover = page.getByTestId('menu-cover');
    await expect(cover).toBeVisible();
    await page.locator('.menu-sheets--first').click();

    let answer = () => {};
    await page.route(/\/week\/menu\?.*title=/, async route => {
      await new Promise<void>(resolve => { answer = resolve; });
      await route.continue().catch(() => {}); // left meanwhile: the request is gone
    });

    const title = page.getByLabel('Titel');
    const sheet = page.locator('#menu-save');
    const name = sheet.getByLabel('Name');
    await title.fill('Festtage');
    await page.getByRole('button', { name: 'Speichern' }).first().click();
    await name.fill('Weihnachten');
    await expect(cover).not.toContainText('Festtage');
    answer();
    await expect(cover).toContainText('Festtage');
    await expect(sheet).toBeVisible();
    await expect(name).toHaveValue('Weihnachten');
    await sheet.getByRole('button', { name: 'Abbrechen' }).click();

    await stubPrint(page);
    await title.fill('Doch nicht');
    await page.getByRole('button', { name: 'Drucken oder als PDF' }).click();
    await page.locator('.back-link').click();
    await expect(page.locator('.plan-week-nav')).toBeVisible();
    answer();
    expect(await printed(page)).toBe(0);

    await page.goto(week);
    const meal = page.locator('.plan-meal').filter({ has: page.locator('a[href="/recipe/yellow-kartoffelgratin"]') }).first();
    await afterPost(page, () => removeMeal(meal));
  });
});

test('Menu: a date typed on the keyboard is sent once it is complete', async ({ page }, info) => {
  test.skip(info.project.name !== 'desktop', 'date fields are typed on a desktop only');

  await page.goto('/week/menu?from=2027-02-02&to=2027-02-03');
  const from = page.getByLabel('Von');
  const sent: string[] = [];
  page.on('request', r => { if (r.url().includes('/week/menu?')) sent.push(r.url()); });

  // Day or month, whichever the browser puts first, passes through "1" on the way to "12".
  await from.focus();
  await page.keyboard.type('12', { delay: 700 });
  await expect(from).toHaveValue(/^2027-(12-02|02-12)$/);
  expect(sent).toHaveLength(0);
  const typed = await from.inputValue();
  await page.keyboard.press('Enter');
  await expect(page).toHaveURL(new RegExp(`from=${typed}`));
  await expect(from).toHaveValue(typed);

  const to = page.getByLabel('Bis');
  await to.focus();
  await page.keyboard.type('11', { delay: 700 });
  const last = await to.inputValue();
  expect(sent).toHaveLength(1);
  await to.blur();
  await expect(page).toHaveURL(new RegExp(`to=${last}`));
  expect(sent).toHaveLength(2);
});
