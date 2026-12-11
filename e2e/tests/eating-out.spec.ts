import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Kitchen card for eating out (wish 14b, ADR 0033): reached from the "Today for" sheet,
// switch the restaurant's language, show it full screen and close it again. Read-only.
test.skip(({ isMobile }) => !isMobile, 'Phone only: the card is shown on a phone in the restaurant.');

test('The kitchen card opens from "Today for", changes language and goes full screen', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/');
  await page.locator('.audience__pill').click();
  const row = page.locator('#audience-label-guest a.audience__out');
  await expect(row).toBeVisible();
  await row.click();

  await expect(page).toHaveURL(/\/auswaerts$/);
  const card = page.locator('#kitchen-card');
  await expect(card).toHaveAttribute('lang', 'de');
  await expect(card.locator('.allergy-card__title')).toHaveText('Bitte beachten');

  await page.locator('.eat__languages a', { hasText: 'Italiano' }).click();
  await expect(page).toHaveURL(/sprache=it/);
  await expect(card).toHaveAttribute('lang', 'it');
  await expect(card.locator('.allergy-card__title')).toHaveText('Per favore, attenzione');
  await expect(page.locator('.eat__languages a[aria-current="true"]')).toContainText('Italiano');
  await expect(page.getByText('Diese Übersetzung ist noch nicht geprüft.')).toBeVisible();
  await expectNoHorizontalScroll(page);

  const full = page.locator('[data-card-full]');
  await expect(full).toBeVisible();
  await full.click();
  await expect(card).toHaveClass(/allergy-card--full/);
  const close = card.locator('[data-card-close]');
  await expect(close).toBeVisible();
  await expect(close).toBeFocused();
  await close.click();
  await expect(card).not.toHaveClass(/allergy-card--full/);
  await expect(close).toBeHidden();
  await expect(full).toBeFocused();

  expect(errors).toEqual([]);
});

test('A person\'s kitchen card opens from their settings page', async ({ page }) => {
  await page.goto('/profile/person/standard');
  await page.locator('a.person-form__card').click();
  await expect(page).toHaveURL(/\/auswaerts\?person=standard$/);
  await expect(page.locator('#kitchen-card')).toBeVisible();

  // "For" adds a second person for this card only: each gets a part of their own.
  await page.locator('.audience__pill').click();
  const sheet = page.locator('#card-for');
  await expect(sheet).toBeVisible();
  const other = sheet.locator('button[name="tippen"][aria-pressed="false"]').first();
  if (await other.count() > 0) {
    await other.click();
    await expect(page).toHaveURL(/fuer=standard/);
    await expect(sheet).toBeVisible();
    await expect(page.locator('#kitchen-card .allergy-card__person').first()).toBeVisible();
  }
});

test('"Share card" opens one sheet: image, text and print; the language is remembered', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/auswaerts');
  await page.locator('.eat__languages a', { hasText: 'Français' }).click();
  await expect(page).toHaveURL(/sprache=fr/);

  // The actions stay on one row on the phone: full screen and share, nothing wraps alone.
  const full = page.locator('[data-card-full]');
  const share = page.locator('[data-tour="kitchen-card-share"]');
  await expect(full).toBeVisible();
  await expect(share).toBeVisible();
  const [a, b] = [await full.boundingBox(), await share.boundingBox()];
  expect(Math.abs((a?.y ?? 0) - (b?.y ?? 1))).toBeLessThan(4);

  await share.click();
  const sheet = page.locator('#card-share');
  await expect(sheet).toBeVisible();
  await expect(sheet.getByRole('heading', { name: 'Karte teilen' })).toBeVisible();
  await expect(sheet.locator('[data-print]')).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Without a share sheet for files (desktop Chromium in CI) the image is saved instead.
  const image = sheet.locator('[data-card-image]');
  await expect(image).toBeVisible();
  const [download] = await Promise.all([page.waitForEvent('download'), image.click()]);
  expect(download.suggestedFilename()).toBe('kitchen-card-fr.png');
  const size = (await download.createReadStream().then(s => new Promise<number>(done => {
    let n = 0; s.on('data', (c: Buffer) => { n += c.length; }); s.on('end', () => done(n));
  })));
  expect(size).toBeGreaterThan(5000);

  await sheet.locator('button[popovertargetaction="hide"]').click();
  await expect(sheet).toBeHidden();

  // Next time the card opens in French without choosing again.
  await page.goto('/auswaerts');
  await expect(page.locator('#kitchen-card')).toHaveAttribute('lang', 'fr');
  await expect(page.locator('.eat__languages a[aria-current="true"]')).toContainText('Français');

  expect(errors).toEqual([]);
});
