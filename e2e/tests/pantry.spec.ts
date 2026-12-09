import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Zu Hause" (wish 20b, docs/features/pantry.md): a ticked-off line is put away with one tap, shows up at
// home, its sheet sets amount and opened date, "Used up" removes it, and the switch leads
// back to the list. Shared list and pantry, so phone run only.

test('At home: put away from the list, edit in the sheet, use up', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared list state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf');
  const item = `Basmatireis ${Date.now()}`;
  await page.locator('#shop-add-name').fill(item);
  await afterPost(page, () => page.locator('form[action="/einkauf/eigener"] button[type=submit]').click());
  await afterPost(page, () => page.locator('.shop-item', { hasText: item }).click());

  const done = page.locator('details.shop-done');
  if (!(await done.evaluate(d => (d as HTMLDetailsElement).open))) {
    await done.locator('.shop-done__summary').click();
  }
  await afterPost(page, () => done.getByRole('button', { name: 'Einräumen' }).click());

  await expect(page).toHaveURL(/\/einkauf\/zuhause$/);
  await expect(page.getByRole('link', { name: /Zu Hause/ })).toHaveAttribute('aria-current', 'page');
  const row = page.getByRole('button', { name: `${item}: Menge, geöffnet, aufgebraucht` });
  await expect(row).toContainText('seit heute');

  await row.click();
  const sheet = page.locator('.pantry-sheet:popover-open');
  await expect(sheet).toBeVisible();
  await sheet.getByLabel('Menge', { exact: true }).fill('500');
  await sheet.getByLabel('Einheit, z. B. g').fill('g');
  // The field's max is the household's today, so the test needs no time zone of its own.
  const opened = sheet.getByLabel('Geöffnet am');
  await opened.fill((await opened.getAttribute('max'))!);
  await expectNoHorizontalScroll(page);
  await afterPost(page, () => sheet.getByRole('button', { name: 'Speichern' }).click());

  await expect(page.locator('.pantry-sheet:popover-open')).toHaveCount(0);
  await expect(row).toContainText('500 g');
  await expect(row).toContainText('offen seit heute');

  await row.click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
  await expect(row).toHaveCount(0);

  await page.getByRole('link', { name: 'Liste', exact: true }).click();
  await expect(page).toHaveURL(/\/einkauf$/);
  expect(errors).toEqual([]);
});

test('At home: add by hand, the switch count grows', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared pantry state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf/zuhause');
  const home = page.getByRole('link', { name: /^Zu Hause/ });
  const countOf = async () => Number(/· (\d+)/.exec((await home.textContent()) ?? '')?.[1] ?? '0');
  const before = await countOf();

  const item = `Olivenöl ${Date.now()}`;
  await page.locator('#pantry-add-name').fill(item);
  await afterPost(page, () => page.getByRole('button', { name: 'Zu Hause eintragen' }).click());

  await expect(page).toHaveURL(/\/einkauf\/zuhause$/);
  const row = page.getByRole('button', { name: `${item}: Menge, geöffnet, aufgebraucht` });
  await expect(row).toContainText('seit heute');
  await expect(home).toHaveText(`Zu Hause · ${before + 1}`);
  await expect(page.locator('#pantry-add-name')).toHaveValue('');
  await expectNoHorizontalScroll(page);

  // Clean up so the shared pantry does not grow with every run.
  await row.click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
  await expect(row).toHaveCount(0);
  expect(errors).toEqual([]);
});

// Opened too long (wish 20d, docs/features/pantry.md point 5): the sheet names the stored rule and its source,
// and an item opened longer ago than the rule shows the quiet clock line on its row and on the Today card.
test('At home: an item open too long gets a quiet hint', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy', 'shared pantry state, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/einkauf/zuhause');
  const item = `Vollmilch ${Date.now()}`;
  await page.locator('#pantry-add-name').fill(item);
  await afterPost(page, () => page.getByRole('button', { name: 'Zu Hause eintragen' }).click());
  const row = page.getByRole('button', { name: `${item}: Menge, geöffnet, aufgebraucht` });
  await expect(row.getByTestId('pantry-keeps')).toHaveCount(0);

  await row.click();
  const sheet = page.locator('.pantry-sheet:popover-open');
  await expect(sheet.getByTestId('pantry-keeps-rule')).toContainText('etwa 5 Tage');
  await expect(sheet.getByRole('link', { name: /^Quelle:/ })).toHaveAttribute('href', /^https:\/\//);
  // Six days before the household's today (the field's max): one day past the rule.
  const opened = sheet.getByLabel('Geöffnet am');
  const max = (await opened.getAttribute('max'))!;
  const day = new Date(`${max}T12:00:00Z`);
  day.setUTCDate(day.getUTCDate() - 6);
  await opened.fill(day.toISOString().slice(0, 10));
  await afterPost(page, () => sheet.getByRole('button', { name: 'Speichern' }).click());

  await expect(page.locator('.pantry-sheet:popover-open')).toHaveCount(0);
  await expect(row.getByTestId('pantry-keeps')).toHaveText('Länger offen als die üblichen 5 Tage');
  await expectNoHorizontalScroll(page);

  // The Today card on the recipe list names it too, and its link leads back to "At home".
  await page.goto('/');
  const todayLine = page.getByTestId('today-opened');
  await expect(todayLine).toContainText(item);
  await expectNoHorizontalScroll(page);
  await todayLine.getByRole('link', { name: 'Zu Hause' }).click();
  await expect(page).toHaveURL(/\/einkauf\/zuhause$/);

  await row.click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
  await expect(row).toHaveCount(0);
  expect(errors).toEqual([]);
});
