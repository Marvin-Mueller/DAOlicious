import type { Locator, Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Cooking for guests (ADR 0047): the host makes a link for a meal on the week plan, a guest
// without an account answers it, joins the party of the dish and can withdraw again. Day
// twelve ahead, so the shared week plan of the other plan specs (days 0 to 6, the move spec's
// day 9, days 10 and 11 below) never overlaps: the menu step counts every dish of the day.
// Phone run only; the dishes and the guest are removed again and the link is ended.

const recipe = '/recipe/yellow-kartoffelgratin';

test('Week plan: a guest answers the invitation link, joins the dish and withdraws', async ({ page, browser }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');

  // A dish for dinner on that day.
  await page.goto(recipe);
  await page.locator('.plan-cta > summary').click();
  const select = page.locator('form[action="/woche/planen"] select[name=day]');
  const day = (await select.locator('option').nth(12).getAttribute('value'))!;
  await select.selectOption(day);
  await page.locator('form[action="/woche/planen"] select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => page.locator('form[action="/woche/planen"] button[type=submit]').click());

  await page.goto(`/woche?ab=${day}`);
  const dayBox = page.locator('.plan-day', { has: page.locator(`a[href*="tag=${day}"]`) });
  await dayBox.getByRole('button', { name: 'Gäste einladen' }).click();
  const sheet = page.locator(`#guests-${day}`);
  await expect(sheet).toBeVisible();
  await sheet.getByText('Abendessen').click();
  await sheet.getByRole('button', { name: 'Link erstellen' }).click();

  // Back on the same day with the sheet open and the link in it, once.
  const field = page.locator('[data-testid=guest-link]');
  await expect(field).toHaveValue(/\/gast\/[A-Za-z0-9_-]{30,}$/);
  await expect(page.locator(`#guests-${day}`)).toBeVisible();
  const link = await field.inputValue();
  await expectNoHorizontalScroll(page);

  // The guest: no account, only the form.
  const guestContext = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  const guest = await guestContext.newPage();
  await guest.goto(link);
  await expect(guest.locator('h1')).toHaveText('Du bist zum Essen eingeladen');
  await expect(guest.locator('a[href^="/recipe"]')).toHaveCount(0);
  await guest.getByLabel('Dein Name').fill('Lena');
  await guest.locator('label[for="guest-histamine"]').click();
  await guest.locator('label[for="guest-consent"]').click();
  await guest.getByRole('button', { name: 'Senden' }).click();
  await expect(guest.locator('h1')).toHaveText('Danke, Lena!');
  await expectNoHorizontalScroll(guest);

  // The host sees the guest in the strip and at the dish's table.
  await page.goto(`/woche?ab=${day}`);
  const strip = dayBox.locator('[data-testid=plan-guests]');
  await expect(strip).toContainText('Gäste zum Abendessen');
  await expect(strip).toContainText('Lena');
  await expect(dayBox.locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) })).toContainText('Lena');

  // Menu for everyone (wish 21c): with the dish removed, the suggestion plans the courses that
  // suit host and guest. The demo recipes are main dishes; other specs may import a starter or
  // dessert into the shared household first, so the count of courses is not fixed.
  const meals = dayBox.locator('.plan-meal');
  await afterPost(page, () => meals.first().locator('form[action="/woche/entfernen"] button').click());
  await expect(meals).toHaveCount(0);
  // The outcome shows inside the strip, where the thumb is (the page scrolls back to the button).
  const suggest = strip.getByRole('button', { name: 'Menü für alle vorschlagen' });
  const notice = strip.locator('.plan-guests__notice');
  await afterPost(page, () => suggest.click());
  await expect(notice).toHaveText(/Gänge? für alle eingeplant\./);
  await expect(notice).toBeInViewport();
  await expect(suggest).toBeInViewport();
  const courses = await meals.count();
  expect(courses).toBeGreaterThan(0);
  await expect(meals.first()).toContainText('Lena');
  await expectNoHorizontalScroll(page);
  // Again: every course that fits is planned already, so nothing new comes in.
  await afterPost(page, () => suggest.click());
  await expect(notice).toHaveText(/Kein passendes Menü gefunden|schon Vorspeise, Hauptgericht und Dessert/);
  await expect(notice).toBeInViewport();
  await expect(meals).toHaveCount(courses);

  // The guest withdraws on the same device: gone from strip and table.
  await guest.getByRole('button', { name: 'Angaben zurückziehen' }).click();
  await expect(guest.getByText('Deine Angaben sind gelöscht.')).toBeVisible();
  await guestContext.close();
  await page.reload();
  await expect(strip).toContainText('Noch keine Antwort.');
  await expect(meals.first()).not.toContainText('Lena');

  // Clean up: end the link (it then opens nothing) and remove the dish.
  await afterPost(page, () => strip.getByRole('button', { name: 'Link beenden' }).click());
  await expect(dayBox.locator('[data-testid=plan-guests]')).toContainText('Link beendet');
  const other = await browser.newPage();
  await other.goto(link);
  await expect(other.locator('h1')).toHaveText('Diese Einladung ist vorbei');
  await other.close();
  for (let left = courses; left > 0; left--) {
    await afterPost(page, () => meals.first().locator('form[action="/woche/entfernen"] button').click());
    await expect(meals).toHaveCount(left - 1);
  }
});

// Shared steps of the tests below: a dinner dish on day `index`, the week of that day, a link.
async function dinnerWithLink(page: Page, index: number) {
  await page.goto(recipe);
  await page.locator('.plan-cta > summary').click();
  const select = page.locator('form[action="/woche/planen"] select[name=day]');
  const day = (await select.locator('option').nth(index).getAttribute('value'))!;
  await select.selectOption(day);
  await page.locator('form[action="/woche/planen"] select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => page.locator('form[action="/woche/planen"] button[type=submit]').click());
  await page.goto(`/woche?ab=${day}`);
  const dayBox = page.locator('.plan-day', { has: page.locator(`a[href*="tag=${day}"]`) });
  const link = await makeLink(page, dayBox, day);
  return { day, dayBox, link };
}

async function makeLink(page: Page, dayBox: Locator, day: string) {
  await dayBox.getByRole('button', { name: 'Gäste einladen' }).click();
  const sheet = page.locator(`#guests-${day}`);
  await expect(sheet).toBeVisible();
  await sheet.getByText('Abendessen').click();
  await sheet.getByRole('button', { name: 'Link erstellen' }).click();
  const field = page.locator('[data-testid=guest-link]');
  await expect(field).toHaveValue(/\/gast\/[A-Za-z0-9_-]{30,}$/);
  return field.inputValue();
}

async function answer(guest: Page, link: string, name: string) {
  await guest.goto(link);
  await guest.getByLabel('Dein Name').fill(name);
  await guest.locator('label[for="guest-consent"]').click();
  await guest.getByRole('button', { name: 'Senden' }).click();
  await expect(guest.locator('h1')).toHaveText(`Danke, ${name}!`);
}

async function cleanUp(page: Page, dayBox: Locator) {
  const strip = dayBox.locator('[data-testid=plan-guests]');
  if (await strip.getByRole('button', { name: 'Link beenden' }).count()) {
    await afterPost(page, () => strip.getByRole('button', { name: 'Link beenden' }).click());
  }
  const meal = dayBox.locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await afterPost(page, () => meal.locator('form[action="/woche/entfernen"] button').click());
  await expect(meal).toHaveCount(0);
}

test('Week plan: the host removes a guest with × in the guest strip', async ({ page, browser }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');
  const { day, dayBox, link } = await dinnerWithLink(page, 10);

  const guestContext = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  await answer(await guestContext.newPage(), link, 'Kim');
  await guestContext.close();

  await page.goto(`/woche?ab=${day}`);
  const strip = dayBox.locator('[data-testid=plan-guests]');
  const dish = dayBox.locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await expect(strip).toContainText('Kim');
  await expect(dish).toContainText('Kim');

  await afterPost(page, () => strip.getByRole('button', { name: 'Kim entfernen' }).click());
  await expect(strip).toContainText('Noch keine Antwort.');
  await expect(strip).not.toContainText('Kim');
  await expect(dish).not.toContainText('Kim');
  await cleanUp(page, dayBox);
});

test('Week plan: "Neuer Link" replaces the link, the guest who answered keeps their page and changes it', async ({ page, browser }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');
  const { day, dayBox, link } = await dinnerWithLink(page, 11);

  const guestContext = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  const guest = await guestContext.newPage();
  await answer(guest, link, 'Noa');

  // The host makes a new link from the strip: the sheet opens again with a different link,
  // and the strip says what happens to the old one.
  await page.goto(`/woche?ab=${day}`);
  const strip = dayBox.locator('[data-testid=plan-guests]');
  await expect(strip).toContainText('Ein neuer Link ersetzt ihn');
  await strip.getByRole('button', { name: 'Neuer Link' }).click();
  const field = page.locator('[data-testid=guest-link]');
  await expect(field).toHaveValue(/\/gast\/[A-Za-z0-9_-]{30,}$/);
  await expect(page.locator(`#guests-${day}`)).toBeVisible();
  const second = await field.inputValue();
  expect(second).not.toBe(link);

  // Someone new with the old link only sees the calm "over" page.
  const stranger = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  const other = await stranger.newPage();
  await other.goto(link);
  await expect(other.locator('h1')).toHaveText('Diese Einladung ist vorbei');
  await stranger.close();

  // The guest who answered still has their page; "Angaben ändern" is filled in, and sending
  // again changes that guest instead of adding a second one.
  await guest.goto(link);
  await expect(guest.locator('h1')).toHaveText('Danke, Noa!');
  await guest.getByRole('link', { name: 'Angaben ändern' }).click();
  await expect(guest.getByLabel('Dein Name')).toHaveValue('Noa');
  await expect(guest.locator('#guest-consent')).toBeChecked();
  await guest.getByLabel('Dein Name').fill('Noa B.');
  await guest.getByRole('button', { name: 'Senden' }).click();
  await expect(guest.locator('h1')).toHaveText('Danke, Noa B.!');
  await guestContext.close();

  await page.goto(`/woche?ab=${day}`);
  await expect(strip.locator('.plan-guests__guest')).toHaveCount(1);
  await expect(strip).toContainText('Noa B.');

  // The sheet warns before replacing the link again.
  await dayBox.getByRole('button', { name: 'Gäste einladen' }).click();
  await expect(page.locator(`#guests-${day} [data-testid=guest-link-replaces]`)).toBeVisible();
  await page.locator(`#guests-${day}`).getByRole('button', { name: 'Fertig' }).click();

  await afterPost(page, () => strip.getByRole('button', { name: 'Noa B. entfernen' }).click());
  await cleanUp(page, dayBox);
});

// Shared steps of the tests below: a dinner dish on day `index`, the week of that day, a link.
async function dinnerWithLink(page: Page, index: number) {
  await page.goto(recipe);
  await page.locator('.plan-cta > summary').click();
  const select = page.locator('form[action="/woche/planen"] select[name=day]');
  const day = (await select.locator('option').nth(index).getAttribute('value'))!;
  await select.selectOption(day);
  await page.locator('form[action="/woche/planen"] select[name=meal]').selectOption('Dinner');
  await afterPost(page, () => page.locator('form[action="/woche/planen"] button[type=submit]').click());
  await page.goto(`/woche?ab=${day}`);
  const dayBox = page.locator('.plan-day', { has: page.locator(`a[href*="tag=${day}"]`) });
  const link = await makeLink(page, dayBox, day);
  return { day, dayBox, link };
}

async function makeLink(page: Page, dayBox: Locator, day: string) {
  await dayBox.getByRole('button', { name: 'Gäste einladen' }).click();
  const sheet = page.locator(`#guests-${day}`);
  await expect(sheet).toBeVisible();
  await sheet.getByText('Abendessen').click();
  await sheet.getByRole('button', { name: 'Link erstellen' }).click();
  const field = page.locator('[data-testid=guest-link]');
  await expect(field).toHaveValue(/\/gast\/[A-Za-z0-9_-]{30,}$/);
  return field.inputValue();
}

async function answer(guest: Page, link: string, name: string) {
  await guest.goto(link);
  await guest.getByLabel('Dein Name').fill(name);
  await guest.locator('label[for="guest-consent"]').click();
  await guest.getByRole('button', { name: 'Senden' }).click();
  await expect(guest.locator('h1')).toHaveText(`Danke, ${name}!`);
}

async function cleanUp(page: Page, dayBox: Locator) {
  const strip = dayBox.locator('[data-testid=plan-guests]');
  if (await strip.getByRole('button', { name: 'Link beenden' }).count()) {
    await afterPost(page, () => strip.getByRole('button', { name: 'Link beenden' }).click());
  }
  const meal = dayBox.locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await afterPost(page, () => meal.locator('form[action="/woche/entfernen"] button').click());
  await expect(meal).toHaveCount(0);
}

test('Week plan: the host removes a guest with × in the guest strip', async ({ page, browser }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');
  const { day, dayBox, link } = await dinnerWithLink(page, 10);

  const guestContext = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  await answer(await guestContext.newPage(), link, 'Kim');
  await guestContext.close();

  await page.goto(`/woche?ab=${day}`);
  const strip = dayBox.locator('[data-testid=plan-guests]');
  const dish = dayBox.locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
  await expect(strip).toContainText('Kim');
  await expect(dish).toContainText('Kim');

  await afterPost(page, () => strip.getByRole('button', { name: 'Kim entfernen' }).click());
  await expect(strip).toContainText('Noch keine Antwort.');
  await expect(strip).not.toContainText('Kim');
  await expect(dish).not.toContainText('Kim');
  await cleanUp(page, dayBox);
});

test('Week plan: "Neuer Link" replaces the link, the guest who answered keeps their page and changes it', async ({ page, browser }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');
  const { day, dayBox, link } = await dinnerWithLink(page, 11);

  const guestContext = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  const guest = await guestContext.newPage();
  await answer(guest, link, 'Noa');

  // The host makes a new link from the strip: the sheet opens again with a different link,
  // and the strip says what happens to the old one.
  await page.goto(`/woche?ab=${day}`);
  const strip = dayBox.locator('[data-testid=plan-guests]');
  await expect(strip).toContainText('Ein neuer Link ersetzt ihn');
  await strip.getByRole('button', { name: 'Neuer Link' }).click();
  const field = page.locator('[data-testid=guest-link]');
  await expect(field).toHaveValue(/\/gast\/[A-Za-z0-9_-]{30,}$/);
  await expect(page.locator(`#guests-${day}`)).toBeVisible();
  const second = await field.inputValue();
  expect(second).not.toBe(link);

  // Someone new with the old link only sees the calm "over" page.
  const stranger = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  const other = await stranger.newPage();
  await other.goto(link);
  await expect(other.locator('h1')).toHaveText('Diese Einladung ist vorbei');
  await stranger.close();

  // The guest who answered still has their page; "Angaben ändern" is filled in, and sending
  // again changes that guest instead of adding a second one.
  await guest.goto(link);
  await expect(guest.locator('h1')).toHaveText('Danke, Noa!');
  await guest.getByRole('link', { name: 'Angaben ändern' }).click();
  await expect(guest.getByLabel('Dein Name')).toHaveValue('Noa');
  await expect(guest.locator('#guest-consent')).toBeChecked();
  await guest.getByLabel('Dein Name').fill('Noa B.');
  await guest.getByRole('button', { name: 'Senden' }).click();
  await expect(guest.locator('h1')).toHaveText('Danke, Noa B.!');
  await guestContext.close();

  await page.goto(`/woche?ab=${day}`);
  await expect(strip.locator('.plan-guests__guest')).toHaveCount(1);
  await expect(strip).toContainText('Noa B.');

  // The sheet warns before replacing the link again.
  await dayBox.getByRole('button', { name: 'Gäste einladen' }).click();
  await expect(page.locator(`#guests-${day} [data-testid=guest-link-replaces]`)).toBeVisible();
  await page.locator(`#guests-${day}`).getByRole('button', { name: 'Fertig' }).click();

  await afterPost(page, () => strip.getByRole('button', { name: 'Noa B. entfernen' }).click());
  await cleanUp(page, dayBox);
});
