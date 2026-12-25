import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Erzählen" (docs/features/family-voices.md): a tone stands in for the microphone, fixed words for
// the speech model (fixtures/speech) and for Claude (fixtures/generated-draft.json).
test.describe.configure({ mode: 'serial' });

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

const words = (page: Page) => page.getByLabel('In Worten');

async function record(page: Page) {
  await page.getByRole('button', { name: 'Aufnehmen', exact: true }).click();
  await expect(page.locator('[data-recorder-time]')).toHaveText('0:02');
  await page.getByRole('button', { name: 'Fertig' }).click();
  await expect(page.getByLabel('Aufnahme anhören')).toBeVisible();
}

const partsLeft = (page: Page) => page.evaluate(() => new Promise<number>(done => {
  const request = indexedDB.open('dao-voice', 1);
  request.onsuccess = () => {
    const keys = request.result.transaction('parts').objectStore('parts').getAllKeys();
    keys.onsuccess = () => done(keys.result.length);
  };
}));

async function toCheckPage(page: Page) {
  await page.getByRole('button', { name: 'Weiter', exact: true }).click();
  await page.waitForURL('**/import/draft/**', { timeout: 30_000 });
  await expect(page.getByRole('switch', { name: 'Aufnahme behalten' })).toBeVisible();
}

async function save(page: Page) {
  await page.getByRole('button', { name: 'Speichern' }).click();
  await page.waitForURL('**/recipe/**', { timeout: 60_000 });
}

test('A told recipe is written down by the device, checked and saved with the voice', async ({ page }) => {
  await page.goto('/import');
  await page.getByRole('link', { name: 'Erzählen' }).click();
  await expect(words(page)).toBeHidden();
  await record(page);

  await expect(page.getByText(/Lädt einmalig \d+ MB/)).toBeVisible();
  await page.getByRole('button', { name: 'Aufschreiben', exact: true }).click();
  await expect(words(page)).toHaveValue('Zwei Pastinaken in Öl anbraten.');
  await expect(page.getByRole('progressbar', { name: 'Schreibt auf' })).toBeHidden();
  await expectNoHorizontalScroll(page);

  await toCheckPage(page);
  await page.getByLabel('Von wem ist das Rezept?').fill('Grossmutter');
  await save(page);

  const card = page.locator('.voice');
  await expect(card.getByRole('heading', { name: 'Grossmutter erzählt' })).toBeVisible();
  await expect.poll(() => card.locator('audio').evaluate(a => (a as HTMLAudioElement).readyState)).toBeGreaterThan(0);
  expect(await partsLeft(page)).toBe(0);
});

test('Without the switch the recording never leaves the device and is deleted there', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);

  let sent = '';
  page.on('request', r => { if (r.method() === 'POST' && r.url().includes('/import/draft/')) sent = r.postDataBuffer()?.toString('latin1') ?? ''; });
  await page.getByRole('switch', { name: 'Aufnahme behalten' }).uncheck();
  await save(page);

  expect(sent).toContain('Form.Title');
  expect(sent).not.toContain('aufnahme.');
  await expect(page.locator('.voice')).toHaveCount(0);
  expect(await partsLeft(page)).toBe(0);
});

test('A closed page keeps recording and words; the written ones are not written twice', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await page.getByRole('button', { name: 'Aufschreiben', exact: true }).click();
  await expect(words(page)).toHaveValue('Zwei Pastinaken in Öl anbraten.');
  await words(page).fill('Drei Pastinaken in Öl anbraten.');

  await page.reload();
  await expect(words(page)).toHaveValue('Drei Pastinaken in Öl anbraten.');
  await expect(page.getByRole('button', { name: 'Aufschreiben', exact: true })).toBeHidden();

  // The model is here by now, so the next recording is written down without asking.
  await page.getByRole('button', { name: 'Neu aufnehmen' }).click();
  await record(page);
  await expect(words(page)).toHaveValue('Zwei Pastinaken in Öl anbraten.');
});

test('A device whose browser closed the page while writing is offered typing instead', async ({ page }) => {
  await page.goto('/import/tell');
  await page.evaluate(() => localStorage.setItem('dao-tell-busy', JSON.stringify('/speech/1')));
  // Leaving a page tidies up, a page closed for its memory does not: put it back on the way in.
  await page.addInitScript(() => {
    if (!localStorage.getItem('dao-tell-weak')) localStorage.setItem('dao-tell-busy', JSON.stringify('/speech/1'));
  });
  await page.reload();
  await record(page);

  await expect(page.getByText('Dieses Gerät schafft das Aufschreiben nicht.')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Aufschreiben', exact: true })).toBeHidden();
  await expect(words(page)).toBeEditable();
});
