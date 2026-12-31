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

  // Not for good: another try writes it down after all.
  await page.getByRole('button', { name: 'Nochmal versuchen' }).click();
  await expect(words(page)).toHaveValue('Zwei Pastinaken in Öl anbraten.');
  await expect(page.getByText('Dieses Gerät schafft das Aufschreiben nicht.')).toBeHidden();
});

test('A window that is still writing is not taken for one that was closed', async ({ page, context }) => {
  await page.goto('/import/tell');
  // As js/pages/tell.js does while it writes.
  await page.evaluate(() => {
    localStorage.setItem('dao-tell-busy', JSON.stringify('/speech/1'));
    return new Promise<void>(held => { void navigator.locks.request('dao-tell', { mode: 'shared' }, () => { held(); return new Promise(() => {}); }); });
  });
  const other = await context.newPage();
  await other.goto('/import/tell');
  await expect(other.locator('[data-tell-retry]')).toBeHidden();
  await expect(other.getByRole('button', { name: 'Aufnehmen', exact: true })).toBeVisible();

  expect(await other.evaluate(() => localStorage.getItem('dao-tell-weak'))).toBeNull();
  expect(await other.evaluate(() => localStorage.getItem('dao-tell-busy'))).not.toBeNull();
});

test('A kept recording joins its words when the recorder was here before the page', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');

  // Closed, then opened on a recipe: from there the recorder comes along and is ready first.
  await page.goto('/recipe/yellow-kartoffelstock');
  await expect(page.locator('script[src*="voice-recorder"]')).toHaveCount(1);
  await page.route('**/tell*.js', async route => { await new Promise(done => setTimeout(done, 500)); await route.continue(); });
  await page.evaluate(() => (window as unknown as { Blazor: { navigateTo(to: string): void } }).Blazor.navigateTo('/import/tell'));

  await expect(page.getByLabel('Aufnahme anhören')).toBeVisible();
  await expect(words(page)).toHaveValue('Zwei Pastinaken anbraten.');
  await expect(page.getByRole('button', { name: 'Aufschreiben', exact: true })).toBeVisible();
  await toCheckPage(page);
  await page.getByRole('button', { name: 'Verwerfen' }).click();
  await page.waitForURL('**/import');
});

test('"Speichern" waits for a recording that is still on its way into the form', async ({ page }) => {
  // Reading the parts back takes its time, as with a long recording on a slow phone.
  await page.addInitScript(() => {
    if (!location.pathname.startsWith('/import/draft/')) return;
    const read = IDBObjectStore.prototype.getAll;
    IDBObjectStore.prototype.getAll = function (this: IDBObjectStore, ...args) {
      const until = performance.now() + 700;
      while (performance.now() < until) { /* busy */ }
      return read.apply(this, args);
    };
  });
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);
  await page.getByLabel('Von wem ist das Rezept?').fill('Gotte');

  // Sent by a script as soon as the page is there: no tap is that quick on a fast machine.
  await page.addInitScript(() => document.addEventListener('DOMContentLoaded', () => {
    const told = 'script[src*="told-voice"]';
    new MutationObserver((_, watch) => {
      const script = document.querySelector(told);
      if (!script) return;
      watch.disconnect();
      script.addEventListener('load', () => {
        (document.querySelector('[name="Form.By"]') as HTMLInputElement).value = 'Gotte';
        (document.querySelector('#draft-form button[value="save"]') as HTMLButtonElement).click();
      });
    }).observe(document.head, { childList: true });
  }));
  await page.reload();
  await page.waitForURL('**/recipe/**', { timeout: 60_000 });

  await expect(page.locator('.voice audio')).toHaveCount(1);
  await expect.poll(() => partsLeft(page)).toBe(0);
});

test('A recording the recipe did not get is offered in its sheet', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);
  // The page's script never put it into the form.
  await page.locator('[data-told-audio]').evaluate((input: HTMLInputElement) => { input.value = ''; });
  await save(page);

  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'done');
  expect(await partsLeft(page)).toBeGreaterThan(0);
  expect(new URL(page.url()).search).toBe('');
});

/** Makes the only recording on the device look as if it was made (and, on the check page, moved) days ago. */
const age = (page: Page, days: number) => page.evaluate(ago => new Promise<number>(done => {
  const request = indexedDB.open('dao-voice', 1);
  request.onsuccess = () => {
    const store = request.result.transaction('parts', 'readwrite').objectStore('parts');
    const all = store.getAll();
    all.onsuccess = () => {
      const id = Date.now() - ago * 24 * 60 * 60 * 1000;
      for (const part of all.result) { store.delete([part.of, part.id, part.n]); store.put({ ...part, id }); }
      store.transaction.oncomplete = () => done(id);
    };
  };
}), days);

test('A recording older than a week still comes along to its check page', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await age(page, 8);
  await page.reload();
  await expect(page.getByLabel('Aufnahme anhören')).toBeVisible();
  await words(page).fill('Zwei Pastinaken anbraten.');

  await toCheckPage(page);
  expect(await partsLeft(page)).toBeGreaterThan(0);
  await page.getByLabel('Von wem ist das Rezept?').fill('Tante');
  await save(page);
  await expect(page.locator('.voice audio')).toHaveCount(1);
});

test('A discard that did not get through takes nothing from the next save', async ({ page, context }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);

  await context.setOffline(true);
  await page.getByRole('button', { name: 'Verwerfen' }).click();
  await expect(page.locator('form#draft-form')).not.toHaveAttribute('aria-busy', 'true');
  await context.setOffline(false);
  await expect(page.getByRole('switch', { name: 'Aufnahme behalten' })).toBeChecked();
  await page.getByLabel('Von wem ist das Rezept?').fill('Onkel');
  await save(page);

  await expect(page.locator('.voice audio')).toHaveCount(1);
  await expect.poll(() => partsLeft(page)).toBe(0);
});

test('Checking one recipe leaves the words of the next one alone', async ({ page, context }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);

  const next = await context.newPage();
  await next.goto('/import/tell');
  await next.evaluate(() => localStorage.setItem('dao-tell-words', JSON.stringify({ id: 5, at: 0, text: 'Vom nächsten Rezept' })));
  await page.reload();
  await expect(page.getByRole('switch', { name: 'Aufnahme behalten' })).toBeVisible();

  expect(await next.evaluate(() => localStorage.getItem('dao-tell-words'))).toContain('Vom nächsten Rezept');
});

test('A full field says so, and writing goes on once there is room', async ({ page }) => {
  await page.goto('/import/tell');
  await expect(page.locator('[data-tell]')).toHaveAttribute('data-live-hold', '');
  await record(page);
  await words(page).fill('a'.repeat(19_990));
  await page.getByRole('button', { name: 'Aufschreiben', exact: true }).click();

  await expect(page.getByText(/^Das Feld ist voll\./)).toBeVisible();
  await words(page).fill('Zuerst schälen.');
  await page.getByRole('button', { name: 'Aufschreiben', exact: true }).click();
  await expect(words(page)).toHaveValue('Zuerst schälen. Zwei Pastinaken in Öl anbraten.');
  await expect(page.getByText(/^Das Feld ist voll\./)).toBeHidden();
});

test('An earlier version of the model leaves the device once the new one is here', async ({ page }) => {
  const kept = () => page.evaluate(async () => (await (await caches.open('dao-speech')).keys()).map(r => new URL(r.url).pathname));
  await page.goto('/import/tell');
  await page.evaluate(async () => (await caches.open('dao-speech')).put('/speech/0/whisper-small/onnx/decoder.onnx', new Response('old')));
  await record(page);
  await page.getByRole('button', { name: 'Aufschreiben', exact: true }).click();
  await expect(words(page)).toHaveValue('Zwei Pastinaken in Öl anbraten.');

  expect(await kept()).toEqual(['/speech/1/whisper-small/onnx/decoder.onnx']);
});

test('The ways in keep their places while the page learns about the clipboard', async ({ page }) => {
  // Without the page's own script: the state before it knows.
  await page.route('**/scan-any*.js', route => route.fulfill({ contentType: 'text/javascript', body: '' }));
  await page.goto('/import');
  const ways = page.locator('.scan-any__ways');
  const before = await ways.evaluate(el => el.clientHeight);
  await page.locator('[data-scan-paste]').evaluate((el: HTMLElement) => { el.dataset.asked = ''; el.hidden = false; });
  expect(await ways.evaluate(el => el.clientHeight)).toBe(before);
});
