import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { test as plain, type Page } from '@playwright/test';
import { cookForStandard } from './cook-for';
import { ownPerson } from './diary-person';

// The last instant actions (docs/plans/instant.md 53b): the people stepper beside the
// ingredients and the diary's "Ohne Beschwerden" show their new state at the tap although every
// post is held back, and the server's re-render (amounts, diary entry) follows. The guest count
// is a cookie of this browser, the diary has a person of its own. Phone run only.
const recipe = 'yellow-kartoffelgratin';
const hold = (page: Page, path: string, status = 0) => page.context().route(`**${path}`, async route => {
  await new Promise(resolve => setTimeout(resolve, 800));
  if (status) await route.fulfill({ status });
  else await route.continue();
});
const stepper = (page: Page) => {
  const form = page.locator('form[action="/for/guests"]');
  return {
    count: form.locator('.portions__count'),
    more: form.getByRole('button', { name: 'Ein Gast mehr' }),
    fewer: form.getByRole('button', { name: 'Ein Gast weniger' }),
  };
};
const people = async (count: ReturnType<typeof stepper>['count']) => Number.parseInt(await count.innerText(), 10);

test('Instant: the people count answers at the tap, the amounts follow', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  const { count, more, fewer } = stepper(page);
  const amounts = page.locator('.amount-line__qty');
  const before = await people(count);
  const amountsBefore = await amounts.allInnerTexts();
  await expect(fewer).toBeDisabled();
  await hold(page, '/for/guests');

  const sent: number[] = [];
  page.on('response', r => { if (r.url().endsWith('/for/guests')) sent.push(r.status()); });
  const tapped = Date.now();
  await more.click();
  await more.click();
  await more.click();
  await fewer.click();
  await expect(count).toHaveText(new RegExp(`^${before + 2} Personen$`));
  expect(Date.now() - tapped).toBeLessThan(800); // before the first held-back post comes back
  await expect(fewer).toBeEnabled();

  // Saved in the order of the taps, then one re-render with the scaled amounts.
  await expect.poll(() => sent, { timeout: 10_000 }).toEqual([204, 204, 204, 204]);
  await expect.poll(() => amounts.allInnerTexts()).not.toEqual(amountsBefore);
  await expect(page.locator('.portions__party')).toContainText('2 Gäste');
  await expect(count).toHaveText(new RegExp(`^${before + 2} Personen$`));
  await expectNoHorizontalScroll(page);

  const scaled = await amounts.allInnerTexts();
  await page.reload();
  expect(await people(count)).toBe(before + 2);
  expect(await amounts.allInnerTexts()).toEqual(scaled);
});

test('Instant: "Ohne Beschwerden" is a tick at the tap and an entry once saved', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'phone run only');
  const { personId, post } = await ownPerson(page, 'Sofort gut');
  try {
    const day = new Date(Date.now() - 86_400_000).toISOString().slice(0, 10);
    await post('/diary/meal', { personId, what: 'Reis', at: `${day}T12:00` });
    await page.goto(`/diary?person=${personId}&added=mahlzeit`);
    await expect(page.locator('.notice--toast')).toHaveCount(1);
    await hold(page, '/diary/no-symptoms');

    const form = page.locator('form[action="/diary/no-symptoms"]');
    const button = form.getByRole('button');
    const answer = page.waitForResponse(r => r.url().endsWith('/diary/no-symptoms'));
    await button.click();
    await expect(form.locator('[data-instant-done]')).toBeVisible({ timeout: 500 });
    await expect(button).toBeHidden();

    // A sheet opened meanwhile stays open: the re-render waits until it is closed.
    await page.getByRole('button', { name: /Spielte noch etwas mit/ }).first().click();
    const sheet = page.locator('.sheet:popover-open');
    await expect(sheet).toBeVisible();
    expect((await answer).status()).toBe(204);
    await page.waitForTimeout(600);
    await expect(sheet).toBeVisible();
    await sheet.getByRole('button', { name: 'Abbrechen' }).click();

    await expect(page.locator('.diary-item', { hasText: 'Ohne Beschwerden' })).toBeVisible();
    await expect(form).toHaveCount(0);
    await expect(page.locator('.notice--toast')).toHaveCount(0); // the meal's toast does not play again
    await expect(page).toHaveURL(new RegExp(`/diary\\?person=${personId}$`));
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

// Plain test: the browser logs the held-back 500 as a console error, which is the point here.
plain('Instant: a people count that is not saved goes back and says so', async ({ page }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  await cookForStandard(page);
  await page.goto(`/recipe/${recipe}`);
  const { count, more, fewer } = stepper(page);
  const before = await count.innerText();
  await hold(page, '/for/guests', 500);

  await more.click();
  await expect(count).not.toHaveText(before);
  await expect(page.getByRole('alert')).toContainText('Nicht gespeichert');
  await expect(count).toHaveText(before);
  await expect(fewer).toBeDisabled();
});

plain('Instant: without script the people count is a plain form post', async ({ browser }, info) => {
  plain.skip(info.project.name !== 'handy', 'phone run only');
  const context = await browser.newContext({ ...info.project.use, javaScriptEnabled: false });
  const page = await context.newPage();
  try {
    await cookForStandard(page);
    await page.goto(`/recipe/${recipe}`);
    const { count, more, fewer } = stepper(page);
    const before = await people(count);
    await more.click();
    await expect(count).toHaveText(`${before + 1} Personen`);
    await expect(page).toHaveURL(/#zutaten$/);
    await fewer.click();
    expect(await people(count)).toBe(before);
  } finally {
    await context.close();
  }
});
