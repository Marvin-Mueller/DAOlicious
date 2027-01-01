import { test as base, expect, type Locator, type Page } from '@playwright/test';

// Every test fails on console errors, uncaught exceptions and horizontal scrolling,
// the three things a user notices first on the phone.
// The specs run in parallel on one demo household, so every open page would refresh whenever
// another spec stores something, in the middle of a tap. Pages therefore follow the live
// stream only in the specs that test it: test.use({ live: true }). Without EventSource the app
// opens none; routing /live away instead would make Playwright intercept every request.
export const test = base.extend<{ page: Page; live: boolean }>({
  live: [false, { option: true }],
  context: async ({ context, live }, use) => {
    if (!live) await context.addInitScript(() => { Reflect.deleteProperty(window, 'EventSource'); });
    await use(context);
  },
  page: async ({ page }, use) => {
    const errors: string[] = [];
    // With the URL: "Failed to load resource" alone does not say which one.
    page.on('console', m => { if (m.type() === 'error') errors.push(`${m.text()} (${m.location().url})`); });
    page.on('pageerror', e => errors.push(e.message));
    await use(page);
    expect(errors, 'Konsolenfehler').toEqual([]);
  },
});

export async function expectNoHorizontalScroll(page: Page): Promise<void> {
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
  expect(overflow, 'seitliches Scrollen').toBeLessThanOrEqual(1);
}

export { expect };

/** Runs a form post of the app and waits until Blazor's enhanced navigation has patched the page. */
export async function afterPost(page: Page, action: () => Promise<void>): Promise<void> {
  const done = page.evaluate(() => new Promise<void>(resolve => {
    (window as unknown as { Blazor: { addEventListener: (e: string, f: () => void) => void } })
      .Blazor.addEventListener('enhancedload', () => resolve());
  }));
  done.catch(() => {}); // when the action fails, its error counts, not the page going away later
  await action();
  await done;
}

/** Taps a control of an instant action (js/instant.js) and waits until its post is saved. */
export async function afterInstant(page: Page, action: () => Promise<void>): Promise<void> {
  const saved = page.waitForResponse(r => r.request().method() === 'POST' && r.request().headers()['x-dao-instant'] === '1');
  await action();
  await saved;
}

/**
 * Opens "Erledigt" on the shopping list. The app keeps the section open when it re-renders after a
 * tick, so a plain tap on its summary would close it again whenever it is already open.
 */
export async function openDone(page: Page): Promise<void> {
  const done = page.locator('details.shop-done');
  await expect(async () => {
    if (!(await done.evaluate(d => (d as HTMLDetailsElement).open, undefined, { timeout: 3_000 }))) {
      await done.locator('.shop-done__summary').click({ timeout: 3_000 });
    }
    await expect(done).toHaveAttribute('open', '', { timeout: 1_000 });
  }).toPass({ timeout: 10_000 });
}

/** Opens a group of the person page as its sheet, e.g. 'allergies', 'own', 'taste'. */
export async function openPersonSheet(page: Page, id: string): Promise<void> {
  if (await page.locator('.settings-sheet:popover-open').count() > 0) {
    await closePersonSheet(page);
  }
  await page.getByTestId(`person-row-${id}`).click();
  await expect(page.locator(`#person-${id}`)).toBeVisible();
}

/** Closes the open sheet of the person page with its ×, so the page's save button is reachable again. */
export async function closePersonSheet(page: Page): Promise<void> {
  await page.locator('.settings-sheet:popover-open .settings-sheet__close').click();
  await expect(page.locator('.settings-sheet:popover-open')).toHaveCount(0);
}

/**
 * Saves the person page: closes an open sheet first, then taps "Speichern" under the rows. A new
 * person with nothing chosen is asked about once: "Keine Einschränkungen".
 */
export async function savePerson(page: Page): Promise<void> {
  if (await page.locator('.settings-sheet:popover-open').count() > 0) {
    await closePersonSheet(page);
  }
  await page.locator('form[action="/profile/save"] .person-form__footer button').click();
  const none = page.locator('[data-no-restrictions] button');
  if (await none.isVisible()) {
    await none.click();
  }
}

/**
 * Runs the action and expects each element to close in steps instead of vanishing at once: its height
 * passes through values in between, however fast the server answers.
 */
export async function expectClosesSmoothly(page: Page, selectors: string[], action: () => Promise<void>): Promise<void> {
  const watched = await Promise.all(selectors.map(selector => page.locator(selector).evaluateHandle(el => {
    const seen: number[] = [];
    const look = () => {
      if (!el.isConnected) return;
      seen.push((el as HTMLElement).offsetHeight);
      requestAnimationFrame(look);
    };
    look();
    return seen;
  })));
  await action();
  for (const [i, heights] of watched.entries()) {
    await expect(page.locator(selectors[i]!)).toHaveCount(0);
    const seen = await heights.jsonValue();
    expect(seen.filter(height => height > 0 && height < seen[0]!).length).toBeGreaterThan(2);
    expect(seen.at(-1)).toBeLessThan(seen[0]! / 2);
  }
}

/**
 * After "Speichern" on a draft check page: saving runs in the background, and the page of the
 * recipe taking shape opens it by itself once it is in.
 */
export async function openSavedRecipe(page: Page, title: string, timeout = 30_000): Promise<void> {
  await expect(page).toHaveURL(/\/recipe\/[^/]+$/, { timeout });
  await expect(page.locator('h1')).toHaveText(title);
}

/** The household's day (Zurich, as the app counts) some days back, as yyyy-MM-dd: after 23:00 UTC the UTC date is a day behind. */
export function householdDay(back = 0): string {
  return addDays(new Date().toLocaleDateString('sv-SE', { timeZone: 'Europe/Zurich' }), -back);
}

/** An ISO day (yyyy-MM-dd) plus some days. Plans that reach past today open the week of that
 * day: on a Sunday "tomorrow" lies in the next week (the week plan runs Monday to Sunday). */
export function addDays(day: string, days: number): string {
  const d = new Date(`${day}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

/** The floating "Nicht gespeichert". By class: it speaks once, so a re-render puts it back without role="alert". */
export const notSaved = (page: Page) => page.locator('.notice--toast.notice--client', { hasText: 'Nicht gespeichert' });

/** Opens a planned dish's "⋯" sheet: move, cook ahead, the freezer step and remove live there. */
export async function openMealMenu(meal: Locator): Promise<void> {
  await meal.locator('.plan-meal__more').first().click();
}

/** Removes a planned dish through its "⋯" sheet (the first dish when the locator matches several). */
export async function removeMeal(meal: Locator): Promise<void> {
  await openMealMenu(meal);
  await meal.locator('form[action="/week/remove"] button').first().click();
}

/** Adds an own line on the shopping list, which has to be open; the app guesses its department. */
export async function addOwnLine(page: Page, name: string): Promise<void> {
  await page.locator('#shop-add-name').fill(name);
  await afterPost(page, () => page.locator('form[action="/shopping/own"] button[type=submit]').click());
}

/** Opens a recipe and puts its ingredients on the shopping list. */
export async function addRecipeToList(page: Page, recipeId: string): Promise<void> {
  await page.goto(`/recipe/${recipeId}`);
  await afterPost(page, () => page.locator('button[form="shop-cta"]').first().click());
}

/** Ticks a line of the shopping list off (or back on); only one line may carry the name. */
export async function tickLine(page: Page, name: string): Promise<void> {
  await afterPost(page, () => page.locator('.shop-item', { hasText: name }).click());
}

/** Opens an open line's item sheet: "⋯" > "Artikel anpassen" first shows the buttons on the rows. */
export async function openItem(page: Page, name: string): Promise<void> {
  const adjusting = page.locator('.shop-edit__done');
  if (!(await adjusting.isVisible())) {
    await page.locator('.page-header__tools > button[popovertarget="shop-more"]').click();
    await page.getByRole('button', { name: 'Artikel anpassen' }).click();
    await expect(adjusting).toBeVisible();
    await expect(adjusting).toBeFocused(); // the pressed row is gone, the keyboard goes on here
  }
  await page.getByRole('button', { name: `${name}: Abteilung und Produkt` }).click();
}

/** Unfolds the line of the trip's market (it stays unfolded for the browser session). */
export async function unfoldTrip(page: Page): Promise<void> {
  const fold = page.locator('.trip-market__fold');
  if (await fold.getAttribute('open') === null) await fold.locator('summary').click();
  await expect(fold).toHaveAttribute('open', '');
}

/** Picks a market in the sheet behind the "+" of the unfolded market line, and unfolds it again. */
export async function pickMarket(page: Page, button: string | RegExp): Promise<void> {
  await unfoldTrip(page);
  await page.locator('button[popovertarget="shop-markets"]').first().click();
  const sheet = page.locator('#shop-markets');
  await afterPost(page, () => sheet.getByRole('button', { name: button }).click());
  await expect(sheet).toBeHidden();
  await unfoldTrip(page);
}

/**
 * Replaces the recipe form's ingredient or step rows with these lines, as pasting a list into
 * the first row does (js/recipe-rows.js).
 */
export async function fillRows(page: Page, kind: 'Ingredient' | 'Step', lines: string): Promise<void> {
  const rows = page.locator(`[data-rows="${kind}"] [data-row-field]`);
  while (await rows.count() > 1) await page.locator(`[data-rows="${kind}"] [data-row-remove]`).first().click();
  await rows.first().fill('');
  await rows.first().evaluate((field, text) => {
    const data = new DataTransfer();
    data.setData('text/plain', text);
    field.dispatchEvent(new ClipboardEvent('paste', { clipboardData: data, bubbles: true, cancelable: true }));
  }, lines.includes('\n') ? lines : `${lines}\n`);
}

/** The recipe form's ingredient or step rows as one text, one line each. */
export async function rowsText(page: Page, kind: 'Ingredient' | 'Step'): Promise<string> {
  const values = await page.locator(`[data-rows="${kind}"] [data-row-field]`).evaluateAll(
    fields => fields.map(f => (f as HTMLInputElement).value.trim()).filter(v => v.length > 0));
  return values.join('\n');
}

/** Deletes a diary entry: its "⋯" opens the sheet with "Entfernen". */
export async function deleteDiaryEntry(item: Locator): Promise<void> {
  await item.getByRole('button', { name: /^Mehr zu / }).click();
  await item.getByRole('button', { name: /^Eintrag entfernen/ }).click();
}

/** The tour's spotlight frames this element (tour.js draws it 6px larger on every side). */
export async function expectTourSpotOn(page: Page, target: Locator) {
  await expect(target).toBeInViewport();
  await expect.poll(async () => {
    const [spot, box] = await Promise.all([page.locator('.tour-spot').boundingBox(), target.boundingBox()]);
    return spot && box ? Math.max(Math.abs(spot.x + 6 - box.x), Math.abs(spot.y + 6 - box.y), Math.abs(spot.height - 12 - box.height)) : Infinity;
  }).toBeLessThanOrEqual(2);
}

/** Opens a folded row of "Mehr zum Rezept" on the recipe page, unless it is open already. */
export async function openExtra(page: Page, row: string): Promise<void> {
  const fold = page.locator(`.recipe-extras ${row} > details`);
  if (await fold.getAttribute('open') === null) await fold.locator('> summary').click();
  await expect(fold).toHaveAttribute('open', '');
}

/** Notes in every frame which closed sheets are drawn, for a page that is still to be opened. */
export const watchClosedSheets = (page: Page) => page.addInitScript(() => {
  const seen = new Set<string>();
  Object.assign(window, { closedSheets: seen });
  const look = () => {
    for (const el of document.querySelectorAll('[popover]:not(:popover-open)')) {
      if (getComputedStyle(el).display !== 'none') seen.add(`${location.pathname} ${el.id || el.className}`);
    }
    requestAnimationFrame(look);
  };
  requestAnimationFrame(look);
});
export const closedSheetsSeen = (page: Page) => page.evaluate(() => [...(window as unknown as { closedSheets: Set<string> }).closedSheets]);
