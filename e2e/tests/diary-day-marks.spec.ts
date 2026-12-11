import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// "Spielte noch etwas mit?" (docs/plans/diary-cofactors.md): the day row opens a sheet with six
// chips; saving shows the marks in the row with "Zählt nicht für Hinweise", "Ändern" opens the
// sheet preset, and saving with no chip removes the mark. The complaint sheet shows the same
// chips preset with today's mark. A person of its own.

test('Diary: a day is marked with what else played a part, changed and cleared', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Tag ${testInfo.project.name}`);
  try {
    await post('/tagebuch/mahlzeit', { personId, what: 'Reis' });
    await page.goto(`/tagebuch?person=${personId}`);

    const ask = page.getByRole('button', { name: 'Heute: Spielte noch etwas mit?' });
    await expect(ask).toBeVisible();
    await expectNoHorizontalScroll(page);
    await tap(ask);
    const sheet = page.locator('form.sheet:popover-open');
    await expect(sheet).toContainText('Was spielte mit?');
    await tap(sheet.locator('label.chip', { hasText: 'Stress' }));
    await tap(sheet.getByRole('button', { name: 'Speichern' }));

    await expect(page.getByText('Tag gespeichert.')).toBeVisible();
    const row = page.locator('.diary-day__row').first();
    await expect(row.locator('.day-marks__mark')).toHaveText(['Stress']);
    await expect(row).toContainText('Zählt nicht für Hinweise');
    await expectNoHorizontalScroll(page);

    await tap(page.getByRole('button', { name: 'Beschwerden', exact: true }));
    const complaint = page.locator('#diary-complaint');
    await expect(complaint.locator('label.chip', { hasText: 'Stress' }).locator('input')).toBeChecked();
    await tap(complaint.getByRole('button', { name: 'Abbrechen' }));

    await tap(row.getByRole('button', { name: 'Heute: ändern, was mitspielte' }));
    const change = page.locator('form.sheet:popover-open');
    await expect(change.locator('label.chip', { hasText: 'Stress' }).locator('input')).toBeChecked();
    await tap(change.locator('label.chip', { hasText: 'Stress' }));
    await tap(change.getByRole('button', { name: 'Speichern' }));

    await expect(page.getByRole('button', { name: 'Heute: Spielte noch etwas mit?' })).toBeVisible();
    await expect(page.locator('.day-marks__mark')).toHaveCount(0);
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});

// Stage 2: a mark that came with complaints on most of its days gets a counting hint of its own.
test('Diary: a mark with complaints on its days shows up in the hints', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Markiert ${testInfo.project.name}`);
  const day = (back: number) => new Date(Date.now() - back * 86_400_000).toISOString().slice(0, 10);
  try {
    for (const back of [2, 3, 4]) {
      await post('/tagebuch/tag', { personId, day: day(back), factor: 'Stress' });
      await post('/tagebuch/beschwerden', { personId, at: `${day(back)}T18:00`, complaint: 'Headache', strength: '2' });
    }
    await post('/tagebuch/ohne-beschwerden', { personId, day: day(5) });
    await page.goto(`/tagebuch?person=${personId}`);

    const hints = page.locator('.diary-hints');
    await expect(hints.getByRole('heading', { name: 'Beschwerden an markierten Tagen' })).toBeVisible();
    const row = hints.locator('.diary-hints__days .diary-hint');
    await expect(row.locator('.diary-hint__name')).toHaveText(['Stress']);
    await expect(row.locator('.diary-hint__count')).toHaveText(['an 3 von 3 Tagen']);
    await expectNoHorizontalScroll(page);
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});
