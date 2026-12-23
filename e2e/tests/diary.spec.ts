import { test, expect, expectNoHorizontalScroll, openPersonSheet, deleteDiaryEntry, expectTourSpotOn } from './fixtures';
import { ownPerson } from './diary-person';

// Food and symptom diary (/diary, ADR 0025): both sheets open with a tap, an entry
// lands in today's list without a reload, and its x deletes it again. Unique texts per
// project, because phone and desktop share the demo app.

test('Diary: log a meal and complaints, then delete them', async ({ page }, testInfo) => {
  const meal = `Testbrot ${testInfo.project.name}`;
  const note = `Testnotiz ${testInfo.project.name}`;
  await page.goto('/diary');
  await expect(page.locator('h1')).toHaveText('Tagebuch');

  // Meal: free text, time stays "now".
  await page.getByRole('button', { name: 'Mahlzeit', exact: true }).click();
  const mealSheet = page.locator('#diary-meal');
  await expect(mealSheet).toBeVisible();
  await mealSheet.getByLabel('Was hast du gegessen?').fill(meal);
  await mealSheet.getByRole('button', { name: 'Eintragen' }).click();
  await expect(page.locator('.diary-item__title', { hasText: meal })).toBeVisible();
  await expect(mealSheet).toBeHidden();

  // Complaints: two chips, strength "Stark", a note from the folded part.
  await page.getByRole('button', { name: 'Mit Beschwerden', exact: true }).click();
  const sheet = page.locator('#diary-complaint');
  await expect(sheet).toBeVisible();
  await sheet.locator('label.chip', { hasText: 'Kopfschmerzen' }).click();
  await sheet.locator('label.chip', { hasText: 'Müdigkeit' }).click();
  await sheet.locator('label.segmented__item', { hasText: 'Stark' }).click();
  await sheet.locator('summary', { hasText: 'Notiz' }).click(); // folded: rarely needed
  await sheet.getByLabel('Notiz (freiwillig)').fill(note);
  await sheet.getByRole('button', { name: 'Eintragen' }).click();
  const complaint = page.locator('.diary-item', { hasText: note });
  await expect(complaint).toContainText('Kopfschmerzen, Müdigkeit');
  await expect(complaint.locator('.diary-strength--3')).toHaveText('Stark');
  await expectNoHorizontalScroll(page);

  // Delete both again.
  await deleteDiaryEntry(complaint);
  await expect(page.locator('.diary-item', { hasText: note })).toHaveCount(0);
  await deleteDiaryEntry(page.locator('.diary-item', { hasText: meal }));
  await expect(page.locator('.diary-item', { hasText: meal })).toHaveCount(0);
});

test('Diary: hints offer suspects and note them in the profile', async ({ page }, testInfo) => {
  // A person of its own, so the noted ingredient changes nobody else's traffic light.
  const { personId, post } = await ownPerson(page, `Tagebuch ${testInfo.project.name}`);
  try {
    const at = (daysAgo: number, hour: number) => {
      const d = new Date(Date.now() - daysAgo * 86_400_000);
      return `${d.toISOString().slice(0, 10)}T${String(hour).padStart(2, '0')}:00`;
    };
    for (let i = 1; i <= 10; i++) {
      await post('/diary/meal', i <= 4
        ? { personId, recipeId: 'yellow-kartoffelgratin', at: at(i, 12) }
        : { personId, what: 'Reis', at: at(i, 12) });
      if (i <= 3) {
        await post('/diary/symptoms', { personId, complaint: 'Stomach', strength: '2', at: at(i, 14) });
      } else {
        // A meal counts as without complaints only on a day confirmed as such.
        await post('/diary/no-symptoms', { personId, day: at(i, 12).slice(0, 10) });
      }
    }

    await page.goto(`/diary?person=${personId}`);
    const hints = page.locator('[data-tour="diary-hints"]');
    await expect(hints).toContainText('Vor Beschwerden öfter dabei');
    await hints.locator('summary', { hasText: 'Mehr dazu' }).click();
    const chip = hints.locator('.diary-hints__learn label.chip').first();
    const word = (await chip.textContent() ?? '').trim();
    expect(word).not.toBe('');
    await chip.click();
    await hints.getByRole('button', { name: 'Unter „Verträgt nicht“ merken' }).click();
    await expect(page.getByText('Unter „Verträgt nicht“ gemerkt.')).toBeVisible();
    await expect(hints.locator('.diary-hints__learn label.chip').filter({ hasText: new RegExp(`^\\s*${word}\\s*$`) })).toHaveCount(0);
    await expectNoHorizontalScroll(page);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: the report for the doctor opens, switches period and offers printing', async ({ page }) => {
  await page.goto('/diary');
  await page.getByRole('link', { name: 'Tagebuch-Bericht' }).click();
  await expect(page.locator('h1')).toHaveText('Tagebuch-Bericht');
  await page.locator('.diary-report__tools a', { hasText: '12 Wochen' }).click();
  await expect(page).toHaveURL(/weeks=12/);
  await expect(page.locator('.diary-report__tools a[aria-current="page"]')).toHaveText('12 Wochen');
  await expect(page.locator('[data-print]')).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Diary: the elimination diet starts, moves to testing, marks a test food and ends', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Auslass ${testInfo.project.name}`);
  try {
    await page.goto(`/diary?person=${personId}`);
    const phase = page.locator('[data-tour="diary-phase"]');
    await phase.locator('summary').click();
    await phase.getByRole('button', { name: 'Karenzphase beginnen' }).click();
    await expect(phase).toContainText('Tag 1');

    await phase.getByRole('button', { name: 'Weiter zur Testphase' }).click();
    await expect(phase.locator('#diary-phase-title')).toContainText('Testphase');

    await page.getByRole('button', { name: 'Mahlzeit', exact: true }).click();
    const sheet = page.locator('#diary-meal');
    await sheet.getByLabel('Was hast du gegessen?').fill('Tomate');
    await sheet.getByRole('switch', { name: /Testlebensmittel/ }).check();
    await sheet.getByRole('button', { name: 'Eintragen' }).click();
    await expect(page.locator('.diary-item', { hasText: 'Tomate' }).locator('.diary-item__test')).toBeVisible();
    await expect(phase).toContainText('1-mal getestet');
    await expectNoHorizontalScroll(page);

    await phase.getByRole('button', { name: 'Auslassdiät beenden' }).click();
    await expect(page.locator('.diary-item--phase', { hasText: 'Auslassdiät beendet' })).toBeVisible();
    await expect(page.locator('details[data-tour="diary-phase"]')).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: a threshold offer is accepted, undone and put off', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'one person is enough; the phone is where it is used');
  // Shakshuka has half a teaspoon of honey: a small amount of fructose per serving.
  const { personId, post } = await ownPerson(page, `Schwelle ${Date.now() % 100000}`, { avoid: 'Fructose' });
  try {
    for (let i = 1; i <= 5; i++) {
      const d = new Date(Date.now() - i * 86_400_000);
      await post('/diary/meal', { personId, recipeId: 'red-shakshuka', at: `${d.toISOString().slice(0, 10)}T12:00` });
      await post('/diary/no-symptoms', { personId, day: d.toISOString().slice(0, 10) });
    }

    await page.goto(`/diary?person=${personId}`);
    const offers = page.locator('.diary-offers');
    await expect(offers).toContainText('Fruktose in kleinen Mengen');
    await expect(offers).toContainText('5-mal ohne Beschwerden');
    await expectNoHorizontalScroll(page);

    await offers.getByRole('button', { name: 'Ja, zählen' }).click();
    await expect(offers.getByRole('status')).toContainText('zählt jetzt als okay');
    await expect(offers.getByRole('button', { name: 'Ja, zählen' })).toHaveCount(0);

    await offers.getByRole('button', { name: 'Rückgängig' }).click();
    await expect(page.getByText('Zurückgenommen.')).toBeVisible();
    await expect(offers.getByRole('button', { name: 'Ja, zählen' })).toBeVisible();

    await offers.getByRole('button', { name: 'Nicht jetzt' }).click();
    await expect(page.locator('.diary-offers')).toHaveCount(0);
    await expect(page.locator('.diary-item', { hasText: 'Shakshuka' }).first()).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: low FODMAP starts, tests a group and its result changes the settings', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `FODMAP ${testInfo.project.name}`);
  try {
    await page.goto(`/diary?person=${personId}`);
    const phase = page.locator('[data-tour="diary-phase"]');
    await phase.locator('summary').click();
    await phase.getByRole('button', { name: 'Low FODMAP beginnen' }).click();
    await expect(phase.locator('#diary-phase-title')).toContainText('Low FODMAP: Karenzphase');

    await phase.getByRole('button', { name: 'Weiter zur Testphase' }).click();
    await expect(phase.locator('#diary-phase-title')).toContainText('Low FODMAP: Testphase');
    const lactose = phase.locator('[data-group="Lactose"]');
    await expect(lactose).toContainText('noch nicht getestet');
    await expect(lactose).toContainText('gemieden');

    await page.getByRole('button', { name: 'Mahlzeit', exact: true }).click();
    const sheet = page.locator('#diary-meal');
    await sheet.getByLabel('Was hast du gegessen?').fill('Glas Milch');
    await sheet.getByLabel('Welche Gruppe testest du?').selectOption('Lactose');
    await sheet.getByRole('button', { name: 'Eintragen' }).click();
    await expect(page.locator('.diary-item', { hasText: 'Glas Milch' }).locator('.diary-item__test')).toBeVisible();
    await expect(lactose).toContainText('1-mal getestet');

    await lactose.getByRole('button', { name: /Vertragen/ }).click();
    await expect(lactose).toContainText('vertragen');
    await expect(lactose.getByRole('button', { name: /Wieder meiden/ })).toBeVisible();
    await expectNoHorizontalScroll(page);

    await phase.getByRole('button', { name: 'Auslassdiät beenden' }).click();
    await expect(page.locator('details[data-tour="diary-phase"]')).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: an ingredient offer is accepted with the amount set in it, shows on the person and is undone', async ({ page }, testInfo) => {
  test.skip(testInfo.project.name !== 'handy', 'one person is enough; the phone is where it is used');
  // The pasta has 75 g crème fraîche per serving: lactose for a person with the lactose axis on.
  const { personId, post } = await ownPerson(page, `Menge ${Date.now() % 100000}`, { lactose: 'true' });
  try {
    for (let i = 1; i <= 5; i++) {
      const d = new Date(Date.now() - i * 86_400_000);
      await post('/diary/meal', { personId, recipeId: 'yellow-pasta-cremefraiche', at: `${d.toISOString().slice(0, 10)}T12:00` });
      await post('/diary/no-symptoms', { personId, day: d.toISOString().slice(0, 10) });
    }

    await page.goto(`/diary?person=${personId}`);
    const offers = page.locator('.diary-offers');
    await expect(offers).toContainText('mit 75 g oder mehr pro Portion');
    await expect(offers).toContainText('mittlere Menge');
    const amount = offers.getByLabel('Menge pro Portion');
    await expect(amount).toHaveValue('75');
    // The person's own amounts show under the stepper: all five meals had 75 g.
    await expect(offers.locator('.diary-offer__logged')).toHaveText('Deine Mahlzeiten: jedes Mal 75 g');
    await expect(amount).toHaveAccessibleDescription('Deine Mahlzeiten: jedes Mal 75 g');
    await expectNoHorizontalScroll(page);

    // The amount is set right in the offer: minus steps down by 5 g before "Ja, zählen".
    await offers.getByRole('button', { name: 'crème fraîche: weniger' }).click();
    await expect(amount).toHaveValue('70');
    await offers.getByRole('button', { name: 'Ja, zählen' }).click();
    await expect(offers.getByRole('status')).toContainText('bis 70 g pro Portion zählt jetzt als okay');
    await offers.getByRole('button', { name: 'Rückgängig' }).click();
    await expect(page.getByText('Zurückgenommen.')).toBeVisible();

    await offers.getByRole('button', { name: 'Ja, zählen' }).click();
    await expect(offers.getByRole('status')).toBeVisible();
    await page.goto(`/profile/person/${personId}`);
    await openPersonSheet(page, 'own');
    await expect(page.locator('.chip-input__chip', { hasText: 'crème fraîche · bis 75 g' })).toBeVisible();
    await expect(page.getByTestId('tolerated-amounts').getByLabel('crème fraîche', { exact: true })).toHaveValue('75');
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: every tour step points at the button it names', async ({ page }) => {
  await page.goto('/diary?tour=tagebuch');
  const title = page.locator('.tour-tip__title');
  const next = page.locator('.tour-tip .btn--primary');
  await expect(title).toHaveText('Dein Tagebuch');
  await next.click();
  await expect(title).toHaveText('Wie geht es dir?');
  await expectTourSpotOn(page, page.locator('.diary-today'));
  await next.click();
  await expect(title).toHaveText('Mahlzeit eintragen');
  await expectTourSpotOn(page, page.locator('.diary__add-meal'));
  await next.click();
  await expect(title).toHaveText('Tagebuch-Bericht');
  await expectTourSpotOn(page, page.locator('[data-tour="diary-report"]'));
});
