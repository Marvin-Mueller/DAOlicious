import type { Page } from '@playwright/test';
import { test, expect, afterPost, expectNoHorizontalScroll } from './fixtures';
import { withBarcodes, withCamera } from './camera';

// The camera that stays open (ADR 0098). The model's fixed answer (e2e/fixtures/generated-draft.json)
// is always "recipe", so a walk along the shelves starts here by correcting it to "Vorräte"; the
// foods it then names are Polenta, Kapern and, not sure, Tapioka: only that one is asked.

/** The camera looks at a shelf: wide bars, elsewhere for every number, so each counts as a new one. */
const shelf = (page: Page, number: number) => page.evaluate(n => {
  const canvas = Object.assign(document.createElement('canvas'), { width: 1280, height: 960 });
  const context = canvas.getContext('2d')!;
  for (let i = 0; i < 6; i++) {
    context.fillStyle = (i >> (n % 3)) & 1 ? 'white' : 'black';
    if (n % 2) context.fillRect(0, i * 160, 1280, 160);
    else context.fillRect(i * 214, 0, 214, 960);
  }
  window.cameraShows = canvas;
}, number);

/** A photo read as "Vorräte"; ends on the walk's check page. */
const startWalk = async (page: Page) => {
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Foto machen' }).click();
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.getByRole('link', { name: /Etwas anderes\?/ }).click();
  await page.getByRole('button', { name: 'Vorräte', exact: true }).click();
  await expect(page.getByRole('checkbox', { name: 'Tapioka' })).toBeVisible({ timeout: 60_000 });
};

/** Undoes the walk in the history: the household is shared by the specs. */
const takeBack = async (page: Page) => {
  await page.goto('/history');
  const row = page.locator(`[id="${await page.locator('[data-history="Scan"]').first().getAttribute('id')}"]`);
  await row.getByRole('button', { name: 'Rückgängig' }).click();
  await expect(row).toHaveClass(/history__row--undone/);
};

test('Open camera: a second product makes rows, a tap brings the first answer back', async ({ page }) => {
  await withBarcodes(page);
  await withCamera(page);
  await page.goto('/scan');
  await expect(page.locator('[data-scan-view]')).toBeVisible();
  const answer = page.locator('[data-keep-now]');
  const rows = page.locator('[data-keep-rows]');

  await page.evaluate(() => { window.cameraShows = window.drawBarcode('2000000000015'); });
  await expect(answer.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible({ timeout: 15_000 });
  await expect(rows).toBeHidden();
  await page.evaluate(() => { window.cameraShows = window.drawBarcode('2000000000022'); });
  await expect(answer.getByRole('heading', { name: 'Reis-Kartoffel-Pfanne Demo' })).toBeVisible({ timeout: 15_000 });
  await expect(rows.getByRole('button')).toHaveText(['Tomatensauce Demo']);

  await rows.getByRole('button', { name: 'Tomatensauce Demo' }).click();
  await expect(answer.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
  await expect(rows.getByRole('button')).toHaveText(['Reis-Kartoffel-Pfanne Demo']);
  await expect(page).toHaveURL(/\/scan$/);
  await expectNoHorizontalScroll(page);
});

test('Open camera: "Weitere Seite" on the check page goes on with the same recipe', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await page.goto('/scan');
  await page.getByRole('button', { name: 'Foto machen' }).click();
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.getByRole('link', { name: 'Weitere Seite' }).click();
  await expect(page).toHaveURL(/\/scan\?after=/);
  await expect(page.locator('[data-scan-view]')).toBeVisible();
  // Sent along with the photo, so the model can compare the two (ScanKeepTests).
  await expect(page.locator('[data-scan-keep]')).toHaveAttribute('data-after', page.url().slice(-32));
  await page.getByRole('button', { name: 'Foto machen' }).click();
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
});

test('Walk along the shelves: the camera takes the photos, what is certain goes home, only a guess is asked', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(180_000);
  await withCamera(page);
  await startWalk(page);
  await expect(page.getByRole('checkbox')).toHaveCount(1);
  await expect(page.getByRole('checkbox', { name: 'Tapioka' })).not.toBeChecked();
  await expectNoHorizontalScroll(page);

  await shelf(page, 1);
  await page.getByRole('link', { name: 'Weiter aufnehmen' }).click();
  const check = page.locator('[data-keep-check]');
  await expect(check).toBeVisible({ timeout: 15_000 });
  await expect(check).toContainText('Prüfen');
  await expect(page.locator('[data-scan-shutter]')).toHaveAttribute('data-auto', 'on');
  await expect(page.getByRole('button', { name: 'Eintippen' })).toBeHidden();
  // Nobody taps: a new shelf in a calm picture is enough.
  const frames = page.locator('.scan-film__frame');
  await expect(frames).toHaveCount(1, { timeout: 15_000 });
  await shelf(page, 2);
  await expect(frames).toHaveCount(2, { timeout: 15_000 });
  await expect(page.locator('.scan-film__frame[data-state="read"]')).toHaveCount(2, { timeout: 60_000 });
  await expect(check.locator('[data-keep-count]')).toHaveText('1');
  await expectNoHorizontalScroll(page);

  await check.click();
  await expect(page).toHaveURL(/\/scan\/[0-9a-f]{32}$/);
  await page.getByRole('checkbox', { name: 'Tapioka' }).check({ timeout: 60_000 });
  await page.getByRole('button', { name: 'Zu Hause einräumen' }).click();
  await expect(page).toHaveURL(/\/shopping\/pantry$/);
  for (const food of ['Polenta', 'Kapern', 'Tapioka']) await expect(page.getByRole('button', { name: new RegExp(`^${food}: `) })).toBeVisible();
  await expect(page.getByRole('link', { name: /Vorräte prüfen/ })).toHaveCount(0);
  await takeBack(page);
  await page.goto('/shopping/pantry');
  await expect(page.getByRole('button', { name: /^(Polenta|Kapern|Tapioka): / })).toHaveCount(0);
});

test('Walk along the shelves: with nothing to ask it ends at home, and its undo asks what the photo is', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await page.goto('/shopping/pantry');
  await page.locator('#pantry-add-name').fill('Tapioka');
  await page.locator('.shop-add__btn').click();
  const tapioka = page.getByRole('button', { name: /^Tapioka: / });
  await expect(tapioka).toBeVisible();

  await page.goto('/scan');
  await page.getByRole('button', { name: 'Foto machen' }).click();
  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.getByRole('link', { name: /Etwas anderes\?/ }).click();
  await page.getByRole('button', { name: 'Vorräte', exact: true }).click();
  await expect(page).toHaveURL(/\/shopping\/pantry/, { timeout: 60_000 });
  const note = page.locator('[data-added-note]');
  await expect(note.getByRole('link', { name: '2 · Jetzt zu Hause' })).toBeVisible();
  await expectNoHorizontalScroll(page);
  await note.getByRole('button', { name: 'Rückgängig' }).click();
  await expect(page).toHaveURL(/\/scan\/[0-9a-f]{32}\?choose=1/);
  await expect(page.getByRole('button', { name: 'Rezept', exact: true })).toBeVisible();

  // The household is shared by the specs.
  await page.goto('/shopping/pantry');
  await tapioka.click();
  await afterPost(page, () => page.locator('.pantry-sheet:popover-open').getByRole('button', { name: 'Aufgebraucht' }).click());
  await expect(tapioka).toHaveCount(0);
});

test('Walk along the shelves: with the camera refused there is still no field for words', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await startWalk(page);
  const walk = page.url();
  await page.addInitScript(() => { navigator.mediaDevices.getUserMedia = () => Promise.reject(new DOMException('', 'NotAllowedError')); });
  await page.goto((await page.getByRole('link', { name: 'Weiter aufnehmen' }).getAttribute('href'))!);
  await expect(page.locator('.scan-view[data-state="refused"]')).toBeVisible({ timeout: 15_000 });
  await expect(page.locator('[data-keep-check]')).toBeVisible();
  await expect(page.locator('.scan-any__words')).toBeHidden();
  // Answered, so the next walk is the only one waiting at home.
  await page.goto(walk);
  await page.getByRole('button', { name: 'Zu Hause einräumen' }).click();
  await expect(page).toHaveURL(/\/shopping\/pantry$/);
  await takeBack(page);
});

test('Walk along the shelves: a photo over the limit is never ticked, and the camera stops', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await startWalk(page);
  const walk = page.url();
  // What the server answers once the photos of the day are used up.
  let asked = 0;
  await page.route('**/scan/*/photos', route => {
    asked++;
    return route.fulfill({ json: { phase: 'stock', title: '', href: new URL(walk).pathname, foods: ['Polenta'], full: true, unread: 0, refused: true, asks: 1 } });
  });
  await page.route('**/scan/*/state', async route => {
    const response = await route.fetch();
    await route.fulfill({ response, json: { ...await response.json(), full: asked > 0 } });
  });

  await shelf(page, 1);
  await page.getByRole('link', { name: 'Weiter aufnehmen' }).click();
  await expect(page.locator('[data-keep-check]')).toBeVisible({ timeout: 15_000 });
  await expect(page.locator('.scan-film__frame[data-state="refused"]')).toHaveCount(1, { timeout: 15_000 });
  await shelf(page, 2);
  await page.waitForTimeout(4000);
  expect(asked).toBe(1);
  await expect(page.locator('.scan-film__frame')).toHaveCount(1);
  await expect(page.locator('.scan-film__frame[data-state="read"]')).toHaveCount(0);

  // The round button is a tick now and leads to the check.
  await page.locator('[data-scan-view]').getByRole('button', { name: 'Prüfen' }).click();
  await expect(page).toHaveURL(walk);
  await page.getByRole('button', { name: 'Zu Hause einräumen' }).click();
  await expect(page.getByRole('link', { name: /Vorräte prüfen/ })).toHaveCount(0);
  await takeBack(page);
});

test('Walk along the shelves: sorted as something else on another tab, the camera stops and shows it', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  await withCamera(page);
  await startWalk(page);
  const walk = page.url();
  await page.getByRole('link', { name: 'Weiter aufnehmen' }).click();
  await expect(page.locator('[data-keep-check]')).toBeVisible({ timeout: 15_000 });

  const other = await page.context().newPage();
  await other.goto(`${walk}?choose=1`);
  await other.getByRole('button', { name: 'Rezept', exact: true }).click();
  await other.waitForURL(url => !url.search.includes('choose'));
  await other.close();

  await expect(page).toHaveURL(/\/import\/draft\//, { timeout: 60_000 });
  await page.locator('button[name="Form.Action"][value="discard"]').click();
  await expect(page).not.toHaveURL(/\/import\/draft\//);
  // It was no shelf, so nothing of it stays at home.
  await page.goto('/shopping/pantry');
  await expect(page.getByRole('button', { name: /^(Polenta|Kapern): / })).toHaveCount(0);
});

test('Walk along the shelves: a barcode nobody knows leads to its product check, and "Zu Hause" back to the walk', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(180_000);
  await withBarcodes(page);
  await withCamera(page);
  await startWalk(page);
  const walk = page.url();
  await page.getByRole('link', { name: 'Weiter aufnehmen' }).click();
  const check = page.locator('[data-keep-check]');
  await expect(check).toBeVisible({ timeout: 15_000 });
  const caught = page.waitForResponse('**/scan/*/codes');
  await page.evaluate(() => { window.cameraShows = window.drawBarcode('2000000000091'); });
  await caught;
  await check.click();

  await expect(page).toHaveURL(walk);
  const unknown = page.getByRole('button', { name: '2000000000091' });
  await expect(unknown).toBeVisible({ timeout: 60_000 });
  await expectNoHorizontalScroll(page);
  await unknown.click();
  await expect(page).toHaveURL(/\/shopping\?scan=2000000000091/);
  await expect(page.locator('#scan').getByText(/Produkt nicht gefunden|Nachschlagen hat nicht geklappt/)).toBeVisible({ timeout: 45_000 });

  await page.goto('/shopping/pantry');
  await page.getByRole('link', { name: /Vorräte prüfen\s*1 Lebensmittel/ }).click();
  await expect(page).toHaveURL(walk);
  await page.getByRole('button', { name: 'Zu Hause einräumen' }).click();
  await expect(page).toHaveURL(/\/shopping\/pantry$/);
  await takeBack(page);
});

test('Open camera: two quick photos name each other, and a walk is never left by itself', async ({ page }) => {
  await withCamera(page);
  const ids = ['a'.repeat(32), 'b'.repeat(32)];
  const after: string[] = [];
  // Slow uploads, answered like the server: on to the address of the new scan.
  await page.route('**/scan', async route => {
    if (route.request().method() !== 'POST') return route.fallback();
    after.push(/name="after"\r\n\r\n(.*)\r\n/.exec(route.request().postDataBuffer()!.toString('latin1'))![1]);
    const id = ids[after.length - 1];
    await new Promise(resolve => { setTimeout(resolve, 1000); });
    await route.fulfill({ status: 302, headers: { location: `/scan/${id}` } });
  });
  let secondRead = false;
  const home = { entry: 'walk', icon: 'home', count: 2, name: null, words: '2 · Jetzt zu Hause', href: '/shopping/pantry' };
  await page.route('**/scan/*', route => (ids.some(id => route.request().url().endsWith(id)) ? route.fulfill({ body: '' }) : route.fallback()));
  await page.route('**/scan/*/state*', route => {
    const isWalk = route.request().url().includes(ids[0]);
    const phase = isWalk ? (after.length < 2 ? 'working' : 'stock') : secondRead ? 'ready' : 'working';
    return route.fulfill({ json: { phase, title: isWalk ? 'Vorräte' : 'Suppe', href: `/scan/${isWalk ? ids[0] : ids[1]}`, foods: isWalk ? ['Reis', 'Linsen'] : [], full: false, unread: 0, refused: false, asks: 0, added: isWalk ? home : null } });
  });

  await page.goto('/scan');
  const shutter = page.getByRole('button', { name: 'Foto machen' });
  await shutter.click();
  await shutter.click();
  await expect(page.locator('[data-keep-check]')).toBeVisible({ timeout: 15_000 });
  expect(after).toEqual(['', ids[0]]);
  // Both foods went home by themselves: a message says so, and there is nothing to check.
  await expect(page.locator('[data-added-note]').getByRole('link', { name: '2 · Jetzt zu Hause' })).toBeVisible();
  await expect(page.locator('[data-keep-check]')).toContainText('Fertig');
  secondRead = true;
  await expect(page.locator('[data-keep-rows]').getByRole('button', { name: 'Suppe' })).toBeEnabled({ timeout: 15_000 });
  await page.waitForTimeout(1500);
  await expect(page).toHaveURL(/\/scan$/);
  await expect(page.locator('[data-keep-check]')).toBeVisible();
});
