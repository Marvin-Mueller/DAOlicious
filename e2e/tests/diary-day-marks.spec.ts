import { test, expect, expectNoHorizontalScroll, householdDay, afterInstant } from './fixtures';
// A failed save logs a console error, which the fixtures' test counts as a failure.
import { test as plainTest } from '@playwright/test';
import { ownPerson } from './diary-person';

type Page = import('@playwright/test').Page;

// The chips a person's diary shows checked for today, read from a fresh page.
async function todayMarks(page: Page, personId: string): Promise<string[]> {
  await page.goto(`/diary?person=${personId}`);
  return page.locator('.diary__else [aria-pressed="true"]').evaluateAll(els => els.map(el => (el as HTMLElement).dataset.factor!).sort());
}

// "Was sonst war" (docs/features/day-marks.md): today's six chips sit on the page and save on
// every tap in the background (instant forms, js/instant.js); a marked day says "Zählt nicht für Hinweise", and the folded part of the complaint
// sheet opens preset with today's mark. Earlier days keep "Spielte noch etwas mit?" in their row,
// which opens the sheet; saving with no chip removes the mark. A person of its own.

test('Diary: today is marked with what else played a part, earlier days through their row', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Tag ${testInfo.project.name}`);
  const yesterday = householdDay(1);
  try {
    await post('/diary/meal', { personId, what: 'Reis' });
    await post('/diary/meal', { personId, what: 'Brot', at: `${yesterday}T12:00` });
    await page.goto(`/diary?person=${personId}`);

    const today = page.locator('.diary__else');
    await tap(today.locator('summary'));
    await expect(page.getByRole('group', { name: 'Was sonst war' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Heute: Spielte noch etwas mit?' })).toHaveCount(0);
    await expectNoHorizontalScroll(page);
    const hint = today.locator('#diary-else-hint');
    await expect(hint).toBeHidden();
    // The fold has finished opening.
    await today.evaluate(e => Promise.all(e.getAnimations({ subtree: true }).map(a => a.finished)));
    const height = (await today.boundingBox())!.height;
    await tap(today.locator('button.chip', { hasText: 'Stress' }));
    await expect(today.locator('button.chip', { hasText: 'Stress' })).toHaveAttribute('aria-pressed', 'true');
    await expect(hint).toBeVisible();
    // The hint's line is kept: nothing below the chips moves on the first tap.
    expect((await today.boundingBox())!.height).toBe(height);
    await expect.poll(() => todayMarks(page, personId)).toEqual(['Stress']);

    await tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
    const complaint = page.locator('#diary-complaint');
    // The page was drawn without a mark, so its fold opens here: a mark is never hidden.
    await expect(complaint.locator('details.diary__fold').first()).toHaveAttribute('open', '');
    await expect(complaint.locator('label.chip', { hasText: 'Stress' }).locator('input')).toBeChecked();
    await expect(complaint.getByRole('textbox', { name: /Notiz/ })).toBeHidden();
    await tap(complaint.getByRole('button', { name: 'Abbrechen' }));

    await tap(today.locator('button.chip', { hasText: 'Stress' }));
    await expect(hint).toBeHidden();
    await expect.poll(() => todayMarks(page, personId)).toEqual([]);

    await tap(page.getByRole('button', { name: /: Spielte noch etwas mit\?$/ }));
    const sheet = page.locator('form.sheet:popover-open');
    await expect(sheet).toContainText('Was spielte mit?');
    await tap(sheet.locator('label.chip', { hasText: 'Alkohol' }));
    await tap(sheet.getByRole('button', { name: 'Speichern' }));
    const row = page.locator('.day-marks--marked');
    await expect(row.locator('.day-marks__mark')).toHaveText(['Alkohol']);

    await tap(page.getByRole('button', { name: /: ändern, was mitspielte$/ }));
    const change = page.locator('form.sheet:popover-open');
    await expect(change.locator('label.chip', { hasText: 'Alkohol' }).locator('input')).toBeChecked();
    await tap(change.locator('label.chip', { hasText: 'Alkohol' }));
    await tap(change.getByRole('button', { name: 'Speichern' }));
    await expect(page.getByRole('button', { name: /: Spielte noch etwas mit\?$/ })).toBeVisible();
    await expect(page.locator('.day-marks__mark')).toHaveCount(0);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

// Stage 2: a mark that came with complaints on most of its days gets a counting hint of its own.
test('Diary: a mark with complaints on its days shows up in the hints', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Markiert ${testInfo.project.name}`);
  const day = (back: number) => householdDay(back);
  try {
    for (const back of [2, 3, 4]) {
      await post('/diary/day', { personId, day: day(back), factor: 'Stress' });
      await post('/diary/symptoms', { personId, at: `${day(back)}T18:00`, complaint: 'Headache', strength: '2' });
    }
    await post('/diary/no-symptoms', { personId, day: day(5) });
    await page.goto(`/diary?person=${personId}`);

    const hints = page.locator('.diary-hints');
    await expect(hints.getByRole('heading', { name: 'Beschwerden an markierten Tagen' })).toBeVisible();
    const row = hints.locator('.diary-hints__days .diary-hint');
    await expect(row.locator('.diary-hint__name')).toHaveText(['Stress']);
    await expect(row.locator('.diary-hint__count')).toHaveText(['an 3 von 3 Tagen']);
    await expectNoHorizontalScroll(page);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: quick taps on two chips while the first is still saving keep both', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Schnell ${testInfo.project.name}`);
  try {
    await post('/diary/meal', { personId, what: 'Reis' });
    await page.goto(`/diary?person=${personId}`);
    await page.context().route('**/diary/day', async route => {
      await new Promise(r => setTimeout(r, 700));
      await route.continue();
    });
    const today = page.locator('.diary__else');
    await tap(today.locator('summary'));
    await tap(today.locator('button.chip', { hasText: 'Alkohol' }));
    await page.waitForTimeout(150);
    await tap(today.locator('button.chip', { hasText: 'Stress' }));
    await expect(today.locator('#diary-else-hint')).toBeVisible();
    await page.waitForTimeout(1600);
    await page.context().unroute('**/diary/day');

    await expect.poll(() => todayMarks(page, personId)).toEqual(['Alcohol', 'Stress']);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: taps still saving when the page switches to another person stay with the first person', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const first = await ownPerson(page, `Erste ${testInfo.project.name}`);
  const second = await ownPerson(page, `Zweite ${testInfo.project.name}`);
  try {
    await page.goto(`/diary?person=${first.personId}`);
    await page.context().route('**/diary/day', async route => {
      await new Promise(r => setTimeout(r, 1500));
      await route.continue();
    });
    const today = page.locator('.diary__else');
    await tap(today.locator('summary'));
    await tap(today.locator('button.chip', { hasText: 'Alkohol' }));
    await tap(today.locator('button.chip', { hasText: 'Stress' }));
    await page.goto(`/diary?person=${second.personId}`);
    await expect(today.locator('[aria-pressed="true"]')).toHaveCount(0);
    await page.waitForTimeout(3500);
    await page.context().unroute('**/diary/day');

    expect(await todayMarks(page, second.personId)).toEqual([]);
    await expect.poll(() => todayMarks(page, first.personId)).toEqual(['Alcohol', 'Stress']);
  } finally {
    await first.post('/profile/delete', { id: first.personId });
    await first.post('/profile/delete', { id: second.personId });
  }
});

plainTest('Diary: a chip whose save does not go out turns back', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Offline ${testInfo.project.name}`);
  try {
    await post('/diary/meal', { personId, what: 'Reis' });
    await page.goto(`/diary?person=${personId}`);
    await page.context().route('**/diary/day', route => route.fulfill({ status: 500 }));
    await tap(page.locator('.diary__else summary'));
    const chip = page.locator('.diary__else button.chip', { hasText: 'Sport' });
    // Quick taps that all fail end where the chip started.
    await tap(chip);
    await tap(chip);
    await tap(chip);
    await expect(page.getByText('Nicht gespeichert')).toBeVisible();
    await expect(chip).toHaveAttribute('aria-pressed', 'false');
    // The complaint sheet starts from what the page shows, so it does not keep the failed tap.
    await tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
    await expect(page.locator('#diary-complaint label.chip', { hasText: 'Sport' }).locator('input')).not.toBeChecked();
    await page.context().unroute('**/diary/day');
    expect(await todayMarks(page, personId)).toEqual([]);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: a complaint for an earlier day keeps that day\'s marks; today without entries has no empty section', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Gestern ${testInfo.project.name}`);
  const yesterday = householdDay(1);
  try {
    await post('/diary/meal', { personId, what: 'Brot', at: `${yesterday}T12:00` });
    await post('/diary/day', { personId, day: yesterday, factor: 'Alcohol' });
    await page.goto(`/diary?person=${personId}`);
    await expect(page.locator('.diary-day')).toHaveCount(1);
    await expect(page.locator('.diary-day__row:empty')).toHaveCount(0);

    await tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
    const sheet = page.locator('#diary-complaint');
    await tap(sheet.locator('label.chip', { hasText: 'Kopfschmerzen' }));
    await sheet.locator('input[name=at]').fill(`${yesterday}T20:00`);
    await tap(sheet.getByRole('button', { name: 'Eintragen' }));
    await expect(sheet).toBeHidden();

    await page.goto(`/diary?person=${personId}`);
    await expect(page.locator('.day-marks__mark')).toHaveText(['Alkohol']);

    // A chip changed in the sheet goes on its own; today's other marks do not come along.
    await post('/diary/day', { personId, day: householdDay(), factor: 'Exercise' });
    await page.goto(`/diary?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
    // The fold is open: today already carries a mark.
    await tap(sheet.locator('label.chip', { hasText: 'Stress' }));
    await tap(sheet.locator('label.chip', { hasText: 'Kopfschmerzen' }));
    await sheet.locator('input[name=at]').fill(`${yesterday}T21:00`);
    await tap(sheet.getByRole('button', { name: 'Eintragen' }));
    await expect(sheet).toBeHidden();
    await page.goto(`/diary?person=${personId}`);
    await expect(page.locator('.day-marks__mark')).toHaveText(['Alkohol', 'Stress']);
    expect(await todayMarks(page, personId)).toEqual(['Exercise']);

    // A chip tapped on and off again in the sheet is not sent; a closed sheet drops its taps.
    await tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
    await tap(sheet.locator('label.chip', { hasText: 'Sport' }));
    await tap(sheet.getByRole('button', { name: 'Abbrechen' }));
    await tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
    await expect(sheet.locator('label.chip', { hasText: 'Sport' }).locator('input')).toBeChecked();
    await tap(sheet.getByRole('button', { name: 'Abbrechen' }));
    await post('/diary/day', { personId, day: householdDay(), factor: 'Period' });
    await page.goto(`/diary?person=${personId}`);
    await tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
    await tap(sheet.locator('label.chip', { hasText: 'Alkohol' }));
    await tap(sheet.locator('label.chip', { hasText: 'Alkohol' }));
    await tap(sheet.locator('label.chip', { hasText: 'Kopfschmerzen' }));
    await tap(sheet.getByRole('button', { name: 'Eintragen' }));
    await expect(sheet).toBeHidden();
    expect(await todayMarks(page, personId)).toEqual(['Period']);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: with no entries, a mark for today keeps the empty diary and adds no day', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Leer ${testInfo.project.name}`);
  try {
    await post('/diary/day', { personId, day: householdDay(), factor: 'Stress' });
    await page.goto(`/diary?person=${personId}`);
    await expect(page.getByText('Noch keine Einträge')).toBeVisible();
    await expect(page.locator('.diary-day')).toHaveCount(0);
    await tap(page.locator('.diary__else button.chip', { hasText: 'Alkohol' }));
    await expect(page.getByText('Noch keine Einträge')).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

// The day check of a guided test whose meal was on an earlier day is an instant form
// (js/instant.js reads and sends it before any submit listener runs). A test meal cannot be
// moved into the past here, so a form built like that check goes on the page: a chip changed
// in it must reach the server, the untouched ones must stay as stored.
test('Diary: chips in an instant form send their change, and keep the other marks of that day', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Sofort ${testInfo.project.name}`);
  const yesterday = householdDay(1);
  try {
    await post('/diary/meal', { personId, what: 'Brot', at: `${yesterday}T12:00` });
    await post('/diary/day', { personId, day: yesterday, factor: 'Alcohol' });
    await page.goto(`/diary?person=${personId}`);
    await page.evaluate(([person, day]) => {
      const token = (document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement).value;
      const form = document.createElement('form');
      form.method = 'post';
      form.action = '/diary/symptoms';
      form.dataset.enhance = '';
      form.dataset.instant = 'done';
      form.id = 'instant-check';
      const add = (tag: string, attrs: Record<string, string>, text = '') => {
        const el = document.createElement(tag);
        for (const [name, value] of Object.entries(attrs)) el.setAttribute(name, value);
        el.textContent = text;
        form.append(el);
        return el;
      };
      const hidden = { __RequestVerificationToken: token, personId: person, complaint: 'Headache', strength: '2', at: `${day}T20:00` };
      for (const [name, value] of Object.entries(hidden)) add('input', { type: 'hidden', name, value });
      add('input', { type: 'hidden', name: 'dayFactors', value: '1', disabled: '', 'data-sent-on-change': '' });
      for (const [value, label] of [['Alcohol', 'Alkohol'], ['Stress', 'Stress']]) {
        const chip = add('label', { class: 'chip' }, label);
        const box = document.createElement('input');
        Object.assign(box, { type: 'checkbox', name: 'factor', value, defaultChecked: value === 'Alcohol' });
        chip.prepend(box);
      }
      add('button', { type: 'submit' }, 'Senden');
      add('span', { 'data-instant-done': '', hidden: '', tabindex: '-1' }, 'Gesendet');
      document.querySelector('main')!.prepend(form);
    }, [personId, yesterday]);
    const form = page.locator('#instant-check');
    await form.getByText('Stress').click();
    await afterInstant(page, () => form.getByRole('button', { name: 'Senden' }).click());

    await page.goto(`/diary?person=${personId}`);
    await expect(page.locator('.day-marks__mark')).toHaveText(['Alkohol', 'Stress']);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('Diary: the hints wait in one row, a tap shows how far they are, and it stays open', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Hinweis ${testInfo.project.name}`);
  try {
    await page.goto(`/diary?person=${personId}`);
    const hints = page.locator('.diary-hints');
    await expect(hints.locator('.fold__summary .share-bar')).toBeVisible();
    await expect(hints.locator('[data-hints-progress]')).toBeHidden();

    await hints.locator('.fold__summary').click();
    await expect(hints.locator('[data-hints-progress]')).toBeVisible();
    await expect(hints.locator('[data-hints-progress] .share-row')).toHaveCount(2);
    await expect(hints.getByText('Ein Hinweis, keine Diagnose')).toBeVisible();
    await expect(hints.locator('.fold__summary .share-bar')).toBeHidden();
    await expectNoHorizontalScroll(page);

    await page.reload();
    await expect(hints.locator('[data-hints-progress]')).toBeVisible();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
