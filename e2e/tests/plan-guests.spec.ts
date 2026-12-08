import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// Cooking for guests (ADR 0047): the host makes a link for a meal on the week plan, a guest
// without an account answers it, joins the party of the dish and can withdraw again. Day
// nine ahead, so the shared week plan of the other plan specs (days 0 to 6) never overlaps.
// Phone run only; the dishes and the guest are removed again and the link is ended.

const recipe = '/recipe/yellow-kartoffelgratin';

test('Week plan: a guest answers the invitation link, joins the dish and withdraws', async ({ page, browser }, info) => {
  test.skip(info.project.name !== 'handy', 'shared week plan, phone run only');

  // A dish for dinner on that day.
  await page.goto(recipe);
  await page.locator('.plan-cta > summary').click();
  const select = page.locator('form[action="/woche/planen"] select[name=day]');
  const day = (await select.locator('option').nth(9).getAttribute('value'))!;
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
  // suit host and guest. The demo recipes are all main dishes, so it is one main dish.
  const meals = dayBox.locator('.plan-meal');
  await afterPost(page, () => meals.first().locator('form[action="/woche/entfernen"] button').click());
  await expect(meals).toHaveCount(0);
  await afterPost(page, () => strip.getByRole('button', { name: 'Menü für alle vorschlagen' }).click());
  await expect(page.locator('.notice').filter({ hasText: '1 Gang für alle eingeplant.' })).toBeVisible();
  await expect(meals).toHaveCount(1);
  await expect(meals.first()).toContainText('Lena');
  await expectNoHorizontalScroll(page);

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
  await afterPost(page, () => meals.first().locator('form[action="/woche/entfernen"] button').click());
  await expect(meals).toHaveCount(0);
});
