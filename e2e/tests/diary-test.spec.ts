import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// Guided test in the test phase (docs/plans/reintroduction.md, stage 1 for low FODMAP): the start
// sheet fills the chosen food's amounts, the card then asks for one task at a time: eat today's
// amount, the day check, tomorrow's amount. A person of its own.

test('Diary: a low FODMAP test is started, eaten and checked day by day', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Test ${testInfo.project.name}`);
  try {
    await post('/tagebuch/phase', { personId, phase: 'Avoidance', diet: 'LowFodmap' });
    await post('/tagebuch/phase', { personId, phase: 'Testing', diet: 'LowFodmap' });

    await page.goto(`/tagebuch?person=${personId}`);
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
    await post('/profile/loeschen', { id: personId });
  }
});

// Stage 2: the result in the pause. Medium complaints after day 1 stop the test; the card
// suggests "Nicht vertragen", says what it changed and takes it back with "Rückgängig".
test('Diary: the result of a stopped test is chosen and undone', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Ergebnis ${testInfo.project.name}`);
  try {
    await post('/tagebuch/phase', { personId, phase: 'Avoidance', diet: 'LowFodmap' });
    await post('/tagebuch/phase', { personId, phase: 'Testing', diet: 'LowFodmap' });
    await page.goto(`/tagebuch?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    await tap(page.locator('#diary-test').getByRole('button', { name: 'Heute starten' }));
    const card = page.locator('[data-test-card]');
    await tap(card.getByRole('button', { name: 'Gegessen' }));
    await expect(card).toContainText('Wie ging');
    await post('/tagebuch/beschwerden', { personId, complaint: 'Bloating', strength: '2' });

    await page.goto(`/tagebuch?person=${personId}`);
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
    await post('/profile/loeschen', { id: personId });
  }
});

// Stage 3: a histamine test types its food; the recipes' stored data decide whether it is known
// and free of allergens the person avoids. Day 1 is typed, days 2 and 3 follow from it.
test('Diary: a histamine test is started with a typed food', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Histamin ${testInfo.project.name}`);
  try {
    await post('/tagebuch/phase', { personId, phase: 'Avoidance', diet: 'Histamine' });
    await post('/tagebuch/phase', { personId, phase: 'Testing', diet: 'Histamine' });

    await page.goto(`/tagebuch?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    const sheet = page.locator('#diary-test');
    await expect(sheet).toBeVisible();
    await sheet.getByLabel('Welches Lebensmittel testest du?').fill('Gibtsnichtkraut');
    await sheet.locator('input[name=grams1]').fill('20');
    await expectNoHorizontalScroll(page);
    await tap(sheet.getByRole('button', { name: 'Heute starten' }));
    await expect(page.getByText('Dieses Lebensmittel kennen die Rezepte noch nicht')).toBeVisible();

    await tap(page.getByRole('button', { name: 'Nächsten Test starten' }));
    await sheet.getByLabel('Welches Lebensmittel testest du?').fill('Tomate');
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
    await post('/profile/loeschen', { id: personId });
  }
});
