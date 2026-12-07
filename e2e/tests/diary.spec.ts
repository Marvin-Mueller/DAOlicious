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

test('Diary: hints offer suspects and note them in the profile', async ({ page }, testInfo) => {
  // A person of its own, so the noted ingredient changes nobody else's traffic light.
  const name = `Tagebuch ${testInfo.project.name}`;
  const token = async () => {
    await page.goto('/tagebuch');
    return page.locator('input[name="__RequestVerificationToken"]').first().inputValue();
  };
  const post = async (url: string, fields: Record<string, string>) =>
    page.request.post(url, { form: { __RequestVerificationToken: await token(), ...fields }, maxRedirects: 0 });

  await post('/profile/speichern', { id: '', name });
  await page.goto('/tagebuch');
  const personId = new URL(await page.locator('.diary__people a', { hasText: name }).getAttribute('href') ?? '', 'http://x').searchParams.get('person')!;
  try {
    const at = (daysAgo: number, hour: number) => {
      const d = new Date(Date.now() - daysAgo * 86_400_000);
      return `${d.toISOString().slice(0, 10)}T${String(hour).padStart(2, '0')}:00`;
    };
    for (let i = 1; i <= 10; i++) {
      await post('/tagebuch/mahlzeit', i <= 4
        ? { personId, recipeId: 'yellow-kartoffelgratin', at: at(i, 12) }
        : { personId, what: 'Reis', at: at(i, 12) });
      if (i <= 3) {
        await post('/tagebuch/beschwerden', { personId, complaint: 'Stomach', strength: '2', at: at(i, 14) });
      }
    }

    await page.goto(`/tagebuch?person=${personId}`);
    const hints = page.locator('[data-tour="diary-hints"]');
    await expect(hints).toContainText('Vor Beschwerden öfter dabei');
    await hints.locator('summary', { hasText: 'Mehr dazu' }).click();
    const chip = hints.locator('.diary-hints__learn label.chip').first();
    const word = (await chip.textContent() ?? '').trim();
    expect(word).not.toBe('');
    await chip.click();
    await hints.getByRole('button', { name: 'Im Profil merken' }).click();
    await expect(page.getByText('Im Profil gemerkt.')).toBeVisible();
    await expect(hints.locator('.diary-hints__learn label.chip').filter({ hasText: new RegExp(`^\\s*${word}\\s*$`) })).toHaveCount(0);
    await expectNoHorizontalScroll(page);
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});

test('Diary: the report for the doctor opens, switches period and offers printing', async ({ page }) => {
  await page.goto('/tagebuch');
  await page.locator('[data-tour="diary-report"]').click();
  await expect(page.locator('h1')).toHaveText('Bericht fürs Arztgespräch');
  await page.locator('.diary-report__tools a', { hasText: '12 Wochen' }).click();
  await expect(page).toHaveURL(/wochen=12/);
  await expect(page.locator('.diary-report__tools a[aria-current="page"]')).toHaveText('12 Wochen');
  await expect(page.locator('[data-print]')).toBeVisible();
  await expectNoHorizontalScroll(page);
});
