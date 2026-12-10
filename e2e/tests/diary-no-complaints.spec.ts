import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// "Ohne Beschwerden" (diary-symptom-free-days): a day with meals but nothing about complaints
// stays unknown and its meals are not counted; one tap under the day records it as a good
// day, the entry shows in the timeline and its x takes it back. A person of its own.

test('Diary: a day is confirmed as without complaints with one tap and taken back', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Gut ${testInfo.project.name}`);
  try {
    const d = new Date(Date.now() - 86_400_000);
    const day = d.toISOString().slice(0, 10);
    await post('/tagebuch/mahlzeit', { personId, what: 'Reis', at: `${day}T12:00` });

    await page.goto(`/tagebuch?person=${personId}`);
    const hints = page.locator('[data-tour="diary-hints"]');
    await expect(hints).toContainText('1 Mahlzeit zählt nicht mit');
    const button = page.getByRole('button', { name: /ohne Beschwerden eintragen$/ });
    await expect(button).toBeVisible();
    await expectNoHorizontalScroll(page);

    await tap(button);
    await expect(page.getByText('Tag ohne Beschwerden eingetragen.')).toBeVisible();
    const entry = page.locator('.diary-item', { hasText: 'Ohne Beschwerden' });
    await expect(entry).toBeVisible();
    await expect(page.getByRole('button', { name: /ohne Beschwerden eintragen$/ })).toHaveCount(0);
    await expect(hints).not.toContainText('zählt nicht mit');
    await expect(hints).toContainText('Bisher: 1 Mahlzeiten, 0 mit Beschwerden.');

    await tap(entry.getByRole('button', { name: 'Eintrag löschen: Ohne Beschwerden' }));
    await expect(page.locator('.diary-item', { hasText: 'Ohne Beschwerden' })).toHaveCount(0);
    await expect(page.getByRole('button', { name: /ohne Beschwerden eintragen$/ })).toBeVisible();
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});
