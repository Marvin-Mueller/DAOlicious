import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { deletePerson, ownPerson } from './diary-person';

// Kitchen card for eating out (ADR 0033): reached from the "Today for" sheet,
// switch the restaurant's language, show it full screen and close it again. Read-only.
test.skip(({ isMobile }) => !isMobile, 'Phone only: the card is shown on a phone in the restaurant.');

test('The kitchen card changes language and goes full screen', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/eating-out');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Auswärts');
  const card = page.locator('#kitchen-card');
  await expect(card).toHaveAttribute('lang', 'de');
  await expect(card.locator('.allergy-card__title')).toHaveText('Bitte beachten');

  await page.locator('.eat__languages').getByRole('button', { name: 'Italiano' }).click();
  await expect(page).toHaveURL(/language=it/);
  await expect(card).toHaveAttribute('lang', 'it');
  await expect(card.locator('.allergy-card__title')).toHaveText('Per favore, attenzione');
  await expect(page.locator('.eat__languages').getByRole('button', { name: 'Italiano' })).toHaveAttribute('aria-pressed', 'true');
  // The chosen language wears the accent, not the ink of other chosen chips.
  const [fill, accent] = await page.locator('.eat__languages [aria-pressed="true"]').evaluate(async el => {
    await Promise.all(el.getAnimations().map(a => a.finished));
    const probe = document.body.appendChild(document.createElement('i'));
    probe.style.color = 'var(--color-accent)';
    const colors = [getComputedStyle(el).backgroundColor, getComputedStyle(probe).color];
    probe.remove();
    return colors;
  });
  expect(fill).toBe(accent);
  await expect(page.getByText('Diese Übersetzung ist noch nicht geprüft.')).toBeVisible();
  await expectNoHorizontalScroll(page);

  // The questions are folded on the page: a tap opens and closes them, full screen shows them.
  const ask = card.locator('.allergy-card__ask .allergy-card__list');
  await expect(ask).toBeHidden();
  const askSummary = card.locator('.allergy-card__ask > summary');
  await askSummary.click();
  await expect(ask).toBeVisible();
  await askSummary.click();
  await expect(ask).toBeHidden();
  // The caution stays on the page, outside the card.
  await expect(page.locator('.eat__hint')).toHaveText('Keine Garantie: Frag nach, wenn du unsicher bist.');

  const full = page.locator('[data-card-full]');
  await expect(full).toBeVisible();
  await full.click();
  await expect(card).toHaveClass(/allergy-card--full/);
  const close = card.locator('[data-card-close]');
  await expect(close).toBeVisible();
  await expect(close).toBeFocused();
  await expect(card.locator('.allergy-card__ask')).toHaveAttribute('open', '');
  await expect(ask).toBeVisible();
  await close.click();
  await expect(card.locator('.allergy-card__ask')).not.toHaveAttribute('open', '');
  await expect(card).not.toHaveClass(/allergy-card--full/);
  await expect(close).toBeHidden();
  await expect(full).toBeFocused();

  expect(errors).toEqual([]);
});

test('The chosen language is in view, also the last one', async ({ page }) => {
  await page.goto('/eating-out?language=pt');
  const chosen = page.locator('.eat__languages').getByRole('button', { name: 'Português' });
  await expect(chosen).toHaveAttribute('aria-pressed', 'true');
  await expect(chosen).toBeInViewport();
});

test('A person\'s kitchen card opens from their settings page', async ({ page }) => {
  // A second person of its own, away from the shared table (householdShown without household):
  // one that another spec added can be deleted while this one runs.
  const name = `Karte ${Date.now() % 100000}`;
  const { personId } = await ownPerson(page, name, { avoid: 'Peanut', householdShown: 'true' });
  try {
    await page.goto('/profile/person/standard');
    await page.locator('a.person-form__card').click();
    await expect(page).toHaveURL(/\/eating-out\?person=standard$/);
    await expect(page.locator('#kitchen-card')).toBeVisible();

    // "For" adds a second person for this card only: each gets a part of their own.
    await page.locator('.audience__pill').click();
    const sheet = page.locator('#card-for');
    await expect(sheet).toBeVisible();
    await sheet.locator('button[name="toggle"]', { hasText: name }).click();
    await expect(page).toHaveURL(/for=standard/);
    await expect(sheet).toBeVisible();
    await expect(page.locator('#kitchen-card .allergy-card__person', { hasText: name })).toBeVisible();
    // The pill shows them side by side, like the one on the recipe list.
    await expect(page.locator('.audience__pill .avatar')).toHaveCount(2);
  } finally {
    await deletePerson(page, personId);
  }
});

test('"Share card" opens one sheet: image, text and print; the language is remembered', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto('/eating-out');
  await page.locator('.eat__languages').getByRole('button', { name: 'Français' }).click();
  await expect(page).toHaveURL(/language=fr/);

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
  await page.goto('/eating-out');
  await expect(page.locator('#kitchen-card')).toHaveAttribute('lang', 'fr');
  await expect(page.locator('.eat__languages').getByRole('button', { name: 'Français' })).toHaveAttribute('aria-pressed', 'true');

  expect(errors).toEqual([]);
});

test('"Avoid traces too" is named on the card, under that allergen only', async ({ page }) => {
  const { personId } = await ownPerson(page, `Spurenkarte ${Date.now() % 100000}`, { avoid: 'Hazelnut', 'tracesToo-Hazelnut': 'true' });
  try {
    await page.goto(`/eating-out?person=${personId}&language=de`);
    const card = page.locator('#kitchen-card');
    const line = card.locator('.allergy-card__list li', { hasText: 'Haselnüsse' });
    await expect(line.locator('.allergy-card__traces')).toHaveText('auch keine Spuren');
    await expect(card.locator('.allergy-card__traces')).toHaveCount(1);

    await page.locator('.eat__languages').getByRole('button', { name: 'English' }).click();
    await expect(card.locator('.allergy-card__traces')).toHaveText('not even traces');
    await expect(page.locator('#kitchen-card-text')).toContainText('hazelnuts – not even traces');
    await expectNoHorizontalScroll(page);
  } finally {
    await deletePerson(page, personId);
  }
});
