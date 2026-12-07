import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Food and symptom diary (/tagebuch, ADR 0025): both sheets open with a tap, an entry
// lands in today's list without a reload, and its x deletes it again. Unique texts per
// project, because phone and desktop share the demo app.

test('Diary: log a meal and complaints, then delete them', async ({ page }, testInfo) => {
  const meal = `Testbrot ${testInfo.project.name}`;
  const note = `Testnotiz ${testInfo.project.name}`;
  await page.goto('/tagebuch');
  await expect(page.locator('h1')).toHaveText('Tagebuch');

  // Meal: free text, time stays "now".
  await page.getByRole('button', { name: 'Mahlzeit', exact: true }).click();
  const mealSheet = page.locator('#diary-meal');
  await expect(mealSheet).toBeVisible();
  await mealSheet.getByLabel('Was hast du gegessen?').fill(meal);
  await mealSheet.getByRole('button', { name: 'Eintragen' }).click();
  await expect(page.locator('.diary-item__title', { hasText: meal })).toBeVisible();
  await expect(mealSheet).toBeHidden();

  // Complaints: two chips, strength "Stark", a note.
  await page.getByRole('button', { name: 'Beschwerden', exact: true }).click();
  const sheet = page.locator('#diary-complaint');
  await expect(sheet).toBeVisible();
  await sheet.locator('label.chip', { hasText: 'Kopfschmerzen' }).click();
  await sheet.locator('label.chip', { hasText: 'Müdigkeit' }).click();
  await sheet.locator('label.segmented__item', { hasText: 'Stark' }).click();
  await sheet.getByLabel('Notiz (freiwillig)').fill(note);
  await sheet.getByRole('button', { name: 'Eintragen' }).click();
  const complaint = page.locator('.diary-item', { hasText: note });
  await expect(complaint).toContainText('Kopfschmerzen, Müdigkeit');
  await expect(complaint.locator('.diary-strength--3')).toHaveText('Stark');
  await expectNoHorizontalScroll(page);

  // Delete both again.
  await complaint.getByRole('button', { name: /Eintrag löschen/ }).click();
  await expect(page.locator('.diary-item', { hasText: note })).toHaveCount(0);
  await page.locator('.diary-item', { hasText: meal }).getByRole('button', { name: /Eintrag löschen/ }).click();
  await expect(page.locator('.diary-item', { hasText: meal })).toHaveCount(0);
});

test('Diary: reachable from the settings', async ({ page }) => {
  await page.goto('/profile');
  await page.locator('a[href="/tagebuch"]').click();
  await expect(page).toHaveURL(/\/tagebuch$/);
  await expect(page.locator('[data-tour="diary-add"]')).toBeVisible();
});
