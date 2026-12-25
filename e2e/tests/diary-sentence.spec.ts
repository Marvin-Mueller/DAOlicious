import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// The diary in one sentence (docs/features/diary-sentence.md): Enter opens a filled sheet, nothing is
// stored before "Eintragen", and a second sentence replaces the first. A person of its own.
test('Diary: one sentence fills the sheet, confirming logs it', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Satz ${testInfo.project.name}`);
  try {
    await page.goto(`/diary?person=${personId}`);
    const field = page.getByRole('textbox', { name: 'In einem Satz' });
    const sheet = page.locator('#diary-sentence');

    await field.fill('Alles gut');
    await field.press('Enter');
    await expect(sheet).toBeVisible();
    await expect(sheet.getByRole('checkbox', { name: 'Ohne Beschwerden' })).toBeChecked();
    await sheet.getByRole('button', { name: 'Abbrechen' }).click();
    await expect(sheet).toBeHidden();
    await expect(page.locator('.diary-item')).toHaveCount(0);

    // Good only for part of the day: the sheet offers a good day but does not tick it.
    await field.fill('Alles gut bis zum Mittagessen');
    await field.press('Enter');
    await expect(sheet.getByText('Nicht verstanden', { exact: false })).toBeVisible();
    await expect(sheet.getByRole('checkbox', { name: 'Ohne Beschwerden' })).not.toBeChecked();
    await sheet.getByRole('button', { name: 'Abbrechen' }).click();
    await expect(sheet).toBeHidden();

    await field.fill('Gestern Abend Käsebrot gegessen, danach starkes Bauchweh');
    await page.getByRole('button', { name: 'Weiter', exact: true }).click();
    await expect(sheet).toBeVisible();
    await expect(sheet.getByRole('checkbox', { name: 'Bauchweh, Durchfall' })).toBeChecked();
    await expect(sheet.getByRole('radio', { name: 'Stark' })).toBeChecked();
    await expect(sheet.getByRole('textbox', { name: 'Was hast du gegessen?' })).toHaveValue('Käsebrot');
    await expect(sheet.getByLabel('Gegessen', { exact: true })).toHaveValue(/T20:00$/);
    await expect(sheet.getByLabel('Wann', { exact: true })).toHaveValue(/T21:00$/);
    await expect(sheet.getByRole('checkbox', { name: 'Ohne Beschwerden' })).toHaveCount(0);
    await expectNoHorizontalScroll(page);
    await sheet.getByRole('button', { name: 'Eintragen' }).click();

    await expect(page.getByText('Eingetragen.', { exact: true })).toBeVisible();
    await expect(sheet).toBeHidden();
    await expect(field).toHaveValue('');
    await expect(page.locator('.diary-item__title', { hasText: 'Käsebrot' })).toBeVisible();
    await expect(page.locator('.diary-item', { hasText: 'Bauchweh, Durchfall' })).toContainText('Stark');
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Today: the sentence comes back to the start page', async ({ page }) => {
  await page.goto('/');
  const field = page.getByRole('textbox', { name: 'In einem Satz' });
  await field.fill('Müde');
  await field.press('Enter');
  const sheet = page.locator('#diary-sentence');
  await expect(sheet.getByRole('checkbox', { name: 'Müdigkeit' })).toBeChecked();
  await expect(page).toHaveURL(/\/$/);
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  await expect(sheet).toBeHidden();
});
