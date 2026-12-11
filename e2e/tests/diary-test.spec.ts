import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// Guided test in the low FODMAP test phase (docs/plans/reintroduction.md, stage 1): the start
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
