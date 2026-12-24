import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Someone tells a recipe (docs/features/family-voices.md). The real microphone is never used: a
// tone stands in for it, everything behind it (recorder, parts on the device, upload, player) is real.
const recipe = '/recipe/green-haehnchen-reis';

test.beforeEach(async ({ page }) => {
  await page.addInitScript(() => {
    navigator.mediaDevices.getUserMedia = async () => {
      const audio = new AudioContext();
      const tone = audio.createOscillator();
      const out = audio.createMediaStreamDestination();
      tone.connect(out);
      tone.start();
      return out.stream;
    };
  });
});

async function openRecorder(page: Page) {
  await page.locator('[popovertarget="recipe-more"]').first().click();
  await page.getByRole('button', { name: 'Stimme aufnehmen' }).click();
  const sheet = page.getByRole('dialog', { name: 'Stimme aufnehmen' });
  await expect(sheet).toBeVisible();
  return sheet;
}

async function removeRecording(page: Page) {
  await page.getByRole('button', { name: 'Aufnahme bearbeiten' }).click();
  const edit = page.getByRole('dialog', { name: 'Aufnahme bearbeiten' });
  await edit.getByText('Aufnahme löschen').click();
  await edit.getByRole('button', { name: 'Endgültig löschen' }).click();
  await expect(page.locator('.voice')).toHaveCount(0);
}

test('A recording survives a closed page, is saved with a name, plays and can be deleted', async ({ page }) => {
  await page.goto(recipe);
  let sheet = await openRecorder(page);
  await expect(sheet.getByRole('button', { name: 'Speichern' })).toBeHidden();
  await sheet.getByRole('button', { name: 'Aufnehmen', exact: true }).click();
  await expect(sheet.locator('[data-recorder-time]')).toHaveText('0:03');

  // Closing the sheet pauses; the time stands still.
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'paused');

  // The page is gone without saving: the recording is offered again.
  await page.reload();
  sheet = await openRecorder(page);
  await expect(sheet.getByText('Diese Aufnahme war noch nicht gespeichert.')).toBeVisible();
  await sheet.getByLabel('Wer erzählt?').fill('Grossmutter');
  await expectNoHorizontalScroll(page);
  await sheet.getByRole('button', { name: 'Speichern' }).click();

  const card = page.locator('.voice');
  await expect(card.getByRole('heading', { name: 'Grossmutter erzählt' })).toBeVisible();
  await expect.poll(() => card.locator('audio').evaluate(a => (a as HTMLAudioElement).readyState)).toBeGreaterThan(0);
  expect(await card.locator('audio').evaluate(a => (a as HTMLAudioElement).error)).toBeNull();

  // Stored on the server, so the device offers nothing any more.
  await page.reload();
  sheet = await openRecorder(page);
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'idle');
  await sheet.getByRole('button', { name: 'Abbrechen' }).click();

  await removeRecording(page);
});

test('"Fertig" shows the recording to listen to, and "Neu aufnehmen" starts over', async ({ page }) => {
  await page.goto(recipe);
  const sheet = await openRecorder(page);
  await sheet.getByRole('button', { name: 'Aufnehmen', exact: true }).click();
  await expect(sheet.locator('[data-recorder-time]')).toHaveText('0:01');
  await sheet.getByRole('button', { name: 'Fertig' }).click();

  await expect(sheet.getByLabel('Aufnahme anhören')).toBeVisible();
  await expect(sheet.getByRole('button', { name: 'Speichern' })).toBeVisible();

  await sheet.getByRole('button', { name: 'Neu aufnehmen' }).click();
  await expect(sheet.getByRole('button', { name: 'Aufnehmen', exact: true })).toBeVisible();
  await expect(sheet.getByRole('button', { name: 'Speichern' })).toBeHidden();
});
