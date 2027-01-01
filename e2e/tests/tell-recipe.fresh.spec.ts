import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, openExtra } from './fixtures';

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

/** Parts kept under the name of "Erzählen" ('tell') or of the check page ('told'). */
const partsUnder = (page: Page, name: 'tell' | 'told') => page.evaluate(wanted => new Promise<number>(done => {
  const request = indexedDB.open('dao-voice', 1);
  request.onsuccess = () => {
    const keys = request.result.transaction('parts').objectStore('parts').getAllKeys();
    keys.onsuccess = () => done(keys.result.filter(key => String((key as string[])[0]).endsWith(`/${wanted}`)).length);
  };
}), name);

async function toCheckPage(page: Page) {
  await page.getByRole('button', { name: 'Weiter', exact: true }).click();
  await page.waitForURL('**/import/draft/**', { timeout: 30_000 });
  await expect(page.getByRole('switch', { name: 'Aufnahme behalten' })).toBeVisible();
}

/** The saved recipe opens the sheet that has the recording it did not get. */
async function expectOffered(page: Page) {
  await expect(page.getByRole('dialog', { name: 'Person und Stimme' })).toBeVisible();
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'done');
  await expect(page.getByText('Diese Aufnahme war noch nicht gespeichert.')).toBeVisible();
  expect(await partsLeft(page)).toBeGreaterThan(0);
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

  await openExtra(page, '#voices');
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
  await page.getByRole('button', { name: /^Nochmals? versuchen$/ }).click();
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
  // The page's own script takes longer than the recorder needs to find the recording.
  await page.evaluate(() => {
    const append = document.head.append.bind(document.head);
    document.head.append = (...added) => {
      const isLate = added.some(el => el instanceof HTMLScriptElement && el.src.includes('/pages/tell'));
      if (isLate) setTimeout(() => append(...added), 500); else append(...added);
    };
  });
  await page.evaluate(() => (window as unknown as { Blazor: { navigateTo(to: string): void } }).Blazor.navigateTo('/import/tell'));

  await expect(page.getByLabel('Aufnahme anhören')).toBeVisible();
  await expect(words(page)).toHaveValue('Zwei Pastinaken anbraten.');
  await expect(page.getByRole('button', { name: 'Aufschreiben', exact: true })).toBeVisible();
  await toCheckPage(page);
  await page.getByRole('button', { name: 'Verwerfen' }).click();
  await page.waitForURL('**/import');
});

test('"Speichern" waits for a recording that is still on its way into the form', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);
  await page.getByLabel('Von wem ist das Rezept?').fill('Gotte');

  // Tapped the moment the page's script has run, long before it has read the recording.
  await page.addInitScript(() => document.addEventListener('load', e => {
    if (!(e.target instanceof HTMLScriptElement) || !e.target.src.includes('told-voice')) return;
    document.querySelector<HTMLInputElement>('[name="Form.By"]')!.value = 'Gotte';
    document.querySelector<HTMLButtonElement>('#draft-form button[value="save"]')!.click();
  }, true));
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

  await expectOffered(page);
  expect(new URL(page.url()).search).toBe('');
});

test('A recipe saved before the check page\'s script ran offers its recording too', async ({ page }) => {
  // Not by a route: the service worker would answer past it.
  await page.addInitScript(() => {
    const append = HTMLHeadElement.prototype.append;
    HTMLHeadElement.prototype.append = function (...added) {
      append.apply(this, added.filter(el => !(el instanceof HTMLScriptElement && el.src.includes('/told-voice'))));
    };
  });
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await page.getByRole('button', { name: 'Weiter', exact: true }).click();
  await page.waitForURL('**/import/draft/**', { timeout: 30_000 });
  await save(page);

  await expectOffered(page);
});

test('A saved recipe nobody opened gets its recording\'s outcome from the server', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);
  await page.getByRole('button', { name: 'Speichern' }).click();
  await page.waitForURL(url => !url.pathname.startsWith('/import/draft/'));
  // Off to another recipe while this one is still being saved.
  await page.goto('/recipe/yellow-kartoffelstock');
  expect(await partsLeft(page)).toBeGreaterThan(0);

  await expect(async () => {
    await page.reload();
    await expect.poll(() => partsLeft(page), { timeout: 2000 }).toBe(0);
  }).toPass({ timeout: 60_000 });
});

test('The recording of a discarded draft waits on "Erzählen"', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await toCheckPage(page);
  await page.getByRole('button', { name: 'Verwerfen' }).click();
  await page.waitForURL('**/import');

  const asked = page.waitForResponse('**/import/told/*');
  await page.goto('/recipe/yellow-kartoffelstock');
  await asked;
  await expect(async () => {
    await page.goto('/import/tell');
    await expect(page.getByLabel('Aufnahme anhören')).toBeVisible({ timeout: 2000 });
  }).toPass();
});

test('A recording whose words no draft came of is back on "Erzählen", with its words', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  // What the status page does once the words are sent; nobody saw it fail.
  await page.evaluate(() => new Promise<void>(done => {
    const request = indexedDB.open('dao-voice', 1);
    request.onsuccess = () => {
      const store = request.result.transaction('parts', 'readwrite').objectStore('parts');
      const all = store.getAll();
      all.onsuccess = () => {
        for (const part of all.result) { store.delete([part.of, part.id, part.n]); store.put({ ...part, of: part.of.replace(/tell$/, 'told') }); }
        store.transaction.oncomplete = () => done();
      };
    };
  }));
  await page.route('**/import/told/*', route => route.fulfill({ json: { state: 'failed' } }));

  await page.goto('/import/tell');
  await expect(page.getByLabel('Aufnahme anhören')).toBeVisible();
  await expect(words(page)).toHaveValue('Zwei Pastinaken anbraten.');
  expect(await partsUnder(page, 'told')).toBe(0);
});

/** Makes the only recording on the device look as if it was made days ago. */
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

test('A second recipe told before the first is checked leaves the first one its recording', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Zwei Pastinaken anbraten.');
  await page.getByRole('button', { name: 'Weiter', exact: true }).click();
  await page.waitForURL(/\/import\/(status|draft)\//, { timeout: 30_000 });
  const first = page.url();
  // Its words are taken, so the recording has left "Erzählen".
  await expect.poll(() => partsUnder(page, 'told')).toBeGreaterThan(0);
  expect(await partsUnder(page, 'tell')).toBe(0);

  await page.goto('/import/tell');
  await expect(page.locator('[data-recorder]')).toHaveAttribute('data-state', 'idle');
  await expect(page.getByLabel('Aufnahme anhören')).toBeHidden();
  await record(page);
  await words(page).fill('Drei Karotten raffeln.');
  await toCheckPage(page);
  await page.getByLabel('Von wem ist das Rezept?').fill('Grossvater');
  await save(page);
  await openExtra(page, '#voices');
  await expect(page.locator('.voice').getByRole('heading', { name: 'Grossvater erzählt' })).toBeVisible();
  expect(await partsUnder(page, 'told')).toBeGreaterThan(0);

  await page.goto(first);
  await page.waitForURL('**/import/draft/**', { timeout: 30_000 });
  await expect(page.getByRole('switch', { name: 'Aufnahme behalten' })).toBeVisible();
  await page.getByLabel('Von wem ist das Rezept?').fill('Grossmutter');
  await save(page);
  await openExtra(page, '#voices');
  const card = page.locator('.voice');
  await expect(card.getByRole('heading', { name: 'Grossmutter erzählt' })).toBeVisible();
  await expect.poll(() => card.locator('audio').evaluate(a => (a as HTMLAudioElement).readyState)).toBeGreaterThan(0);
  expect(await partsLeft(page)).toBe(0);
});

/** A tone as a sound file: 16 bit, one channel. */
function tone(seconds: number) {
  const rate = 16000;
  const sound = Buffer.alloc(44 + seconds * rate * 2);
  sound.write('RIFF', 0);
  sound.writeUInt32LE(sound.length - 8, 4);
  sound.write('WAVEfmt ', 8);
  sound.writeUInt32LE(16, 16);
  sound.writeUInt16LE(1, 20);
  sound.writeUInt16LE(1, 22);
  sound.writeUInt32LE(rate, 24);
  sound.writeUInt32LE(rate * 2, 28);
  sound.writeUInt16LE(2, 32);
  sound.writeUInt16LE(16, 34);
  sound.write('data', 36);
  sound.writeUInt32LE(sound.length - 44, 40);
  for (let i = 0; i < seconds * rate; i++) sound.writeInt16LE(Math.round(8000 * Math.sin(i * 2 * Math.PI * 440 / rate)), 44 + i * 2);
  return sound;
}

test('Writing that goes on after a stop hears the rest, wherever it stopped', async ({ page }) => {
  await page.goto('/import/tell');
  await page.locator('[data-recorder-file]').setInputFiles({ name: 'erzaehlt.wav', mimeType: 'audio/wav', buffer: tone(70) });
  await expect(page.getByLabel('Aufnahme anhören')).toBeVisible();
  await expect(page.getByRole('progressbar', { name: 'Schreibt auf' })).toBeHidden();
  // Stopped at a moment that is no whole sample at the model's rate (64.1 s times 16,000).
  await page.evaluate(() => {
    const { id } = JSON.parse(localStorage.getItem('dao-tell-words')!);
    localStorage.setItem('dao-tell-words', JSON.stringify({ id, at: 64.1, text: 'Zuerst schälen.' }));
  });
  await page.reload();
  await expect(words(page)).toHaveValue('Zuerst schälen.');

  await page.getByRole('button', { name: 'Aufschreiben', exact: true }).click();
  await expect(words(page)).toHaveValue('Zuerst schälen. Zwei Pastinaken in Öl anbraten.');
});

test('A device that cannot keep the recording says so before "Weiter"', async ({ page }) => {
  await page.addInitScript(() => {
    IDBObjectStore.prototype.put = () => { throw new DOMException('full', 'QuotaExceededError'); };
  });
  await page.goto('/import/tell');
  await record(page);

  await expect(page.getByText('Dieses Gerät kann die Aufnahme nicht sichern.')).toBeVisible();
  expect(await partsLeft(page)).toBe(0);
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

test('Spoken words that name the ingredients are no ingredient the draft misses', async ({ page }) => {
  await page.goto('/import/tell');
  await record(page);
  await words(page).fill('Also das ist die Hirsepfanne von der Oma. Du brauchst 150 g Hirse, 2 Pastinaken, 1 EL Rapsöl und 1 Prise Salz. Zuerst die Hirse in Wasser garen.');
  await toCheckPage(page);

  await expect(page.getByLabel('Von wem ist das Rezept?')).toBeVisible();
  await expect(page.locator('.draft-missed')).toHaveCount(0);
  await expect(page.getByText('Also das ist die Hirsepfanne')).toHaveCount(0);
  await save(page);
});
