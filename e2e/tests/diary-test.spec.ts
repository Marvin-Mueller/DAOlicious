import { test, expect, expectNoHorizontalScroll, afterInstant } from './fixtures';
import { ownPerson } from './diary-person';

// Guided test in the test phase (docs/features/reintroduction.md, stage 1 for low FODMAP): the start
// sheet fills the chosen food's amounts, the card then asks for one task at a time: eat today's
// amount, the day check, tomorrow's amount. A person of its own.

test('Diary: a low FODMAP test is started, eaten and checked day by day', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Test ${testInfo.project.name}`);
  try {
    await post('/diary/phase', { personId, phase: 'Avoidance', diet: 'LowFodmap' });
    await post('/diary/phase', { personId, phase: 'Testing', diet: 'LowFodmap' });

    await page.goto(`/diary?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    const sheet = page.locator('#diary-test');
    await expect(sheet).toBeVisible();
    await expect(sheet.locator('input[name=grams1]')).toHaveValue(/^\d+$/);

    await tap(sheet.locator('label.chip', { hasText: 'Mango' }));
    await expect(sheet.locator('input[name=grams1]')).toHaveValue('75');
    await expect(sheet.locator('input[name=grams2]')).toHaveValue('150');
    await expect(sheet.locator('input[name=grams3]')).toHaveValue('225');
    await expectNoHorizontalScroll(page);
    await tap(sheet.getByRole('button', { name: 'Heute starten' }));

    const card = page.locator('[data-test-card]');
    await expect(card).toContainText('Heute: 75 g Mango');
    await expect(card.locator('.test-strip__day')).toHaveCount(4);
    await expectNoHorizontalScroll(page);

    await tap(card.getByRole('button', { name: 'Gegessen' }));
    await expect(card).toContainText('Wie ging');
    await expect(card.locator('[data-state="Open"]')).toBeVisible();

    await tap(card.getByRole('button', { name: 'Ohne Beschwerden' }));
    await expect(card).toContainText('Morgen: 150 g Mango');
    await expect(card.locator('[data-state="NoComplaints"]')).toBeVisible();

    await tap(card.getByRole('button', { name: 'Test beenden' }));
    await expect(page.getByRole('button', { name: 'Nächsten Test starten' })).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

// Stage 2: the result in the pause. Medium complaints after day 1 stop the test; the card
// suggests "Nicht vertragen", says what it changed and takes it back with "Rückgängig".
test('Diary: the result of a stopped test is chosen and undone', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Ergebnis ${testInfo.project.name}`);
  try {
    await post('/diary/phase', { personId, phase: 'Avoidance', diet: 'LowFodmap' });
    await post('/diary/phase', { personId, phase: 'Testing', diet: 'LowFodmap' });
    await page.goto(`/diary?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    await tap(page.locator('#diary-test').getByRole('button', { name: 'Heute starten' }));
    const card = page.locator('[data-test-card]');
    await tap(card.getByRole('button', { name: 'Gegessen' }));
    await expect(card).toContainText('Wie ging');
    await post('/diary/symptoms', { personId, complaint: 'Bloating', strength: '2' });

    await page.goto(`/diary?person=${personId}`);
    const result = card.locator('[data-test-result]');
    await expect(card).toHaveAttribute('data-step', 'Pause');
    await expect(result).toContainText('Was nimmst du mit?');
    const suggested = result.locator('button[data-outcome="NotTolerated"]');
    await expect(suggested).toContainText('Vorschlag');
    await expect(result.locator('button[data-outcome="Tolerated"]')).toHaveCount(0);
    await expectNoHorizontalScroll(page);

    await tap(suggested);
    await expect(result).toHaveAttribute('data-test-result', 'saved');
    await expect(result).toContainText('meidest du weiter');

    await tap(result.getByRole('button', { name: 'Rückgängig' }));
    await expect(card.locator('[data-test-result]')).toContainText('Was nimmst du mit?');
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

// Stage 3: a histamine test types its food; the recipes' stored data decide whether it is known
// and free of allergens the person avoids. Day 1 is typed, days 2 and 3 follow from it.
test('Diary: a histamine test is started with a typed food', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Histamin ${testInfo.project.name}`);
  try {
    await post('/diary/phase', { personId, phase: 'Avoidance', diet: 'Histamine' });
    await post('/diary/phase', { personId, phase: 'Testing', diet: 'Histamine' });

    await page.goto(`/diary?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    const sheet = page.locator('#diary-test');
    await expect(sheet).toBeVisible();
    await sheet.getByLabel('Welches Lebensmittel testest du?').fill('Gibtsnichtkraut');
    await sheet.locator('input[name=grams1]').fill('20');
    await expectNoHorizontalScroll(page);
    await tap(sheet.getByRole('button', { name: 'Heute starten' }));
    await expect(page.getByText('Dieses Lebensmittel kennen die Rezepte noch nicht')).toBeVisible();

    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    const food = sheet.getByLabel('Welches Lebensmittel testest du?');
    // The browser draws the suggestions itself, so read the list the field is tied to.
    const offered = await food.evaluate((el: HTMLInputElement) => [...(el.list?.options ?? [])].map(o => o.value));
    expect(offered).toContain('Tomate');
    await food.fill('Tomate');
    await sheet.locator('input[name=grams1]').fill('20');
    await tap(sheet.getByRole('button', { name: 'Heute starten' }));

    const card = page.locator('[data-test-card]');
    await expect(card).toContainText('Test: Histamin');
    await expect(card).toContainText('Heute: 20 g Tomate');
    await expect(card.locator('.test-strip__amount')).toContainText(['20 g', '40 g', '60 g']);
    await expectNoHorizontalScroll(page);

    await tap(card.getByRole('button', { name: 'Test beenden' }));
    await expect(page.getByRole('button', { name: 'Nächsten Test starten' })).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

// Stage 4: the start sheet suggests a food from the person's own diary (a meal marked as a test
// by hand), one tap fills the field; the day check keeps what else played a part that day.
test('Diary: a suggested food is tested and the day check marks the day', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Tagescheck ${testInfo.project.name}`);
  try {
    await post('/diary/phase', { personId, phase: 'Avoidance', diet: 'Histamine' });
    await post('/diary/phase', { personId, phase: 'Testing', diet: 'Histamine' });
    const yesterday = new Date(Date.now() - 86_400_000).toISOString().slice(0, 10);
    await post('/diary/meal', { personId, what: 'Tomate', test: 'true', at: `${yesterday}T12:00` });

    await page.goto(`/diary?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    const sheet = page.locator('#diary-test');
    const suggestions = sheet.locator('[data-test-suggestions]');
    await expect(suggestions.getByRole('button', { name: 'Tomate' })).toBeVisible();
    await tap(suggestions.getByRole('button', { name: 'Tomate' }));
    await expect(sheet.getByLabel('Welches Lebensmittel testest du?')).toHaveValue('Tomate');
    await sheet.locator('input[name=grams1]').fill('20');
    await expectNoHorizontalScroll(page);
    await tap(sheet.getByRole('button', { name: 'Heute starten' }));

    const card = page.locator('[data-test-card]');
    await tap(card.getByRole('button', { name: 'Gegessen' }));
    const check = card.locator('[data-test-check]');
    // Eaten today: what else played a part is marked with the day's chips on the page, not again in the card.
    await expect(check.locator('input[name=factor]')).toHaveCount(0);
    await tap(page.locator('.diary__else summary'));
    const alcohol = page.locator('.diary__else button.chip', { hasText: 'Alkohol' });
    await afterInstant(page, () => tap(alcohol));
    await expect(alcohol).toHaveAttribute('aria-pressed', 'true');
    await expectNoHorizontalScroll(page);
    await tap(check.getByRole('button', { name: 'Ohne Beschwerden' }));

    await expect(card).toContainText('Morgen: 40 g Tomate');
    await expect(page.locator('main')).toContainText('Alkohol');
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
