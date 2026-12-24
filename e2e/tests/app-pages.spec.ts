import { expect, test, type Page } from '@playwright/test';

// The native app's own content, tapped in a browser: tests/DAOlicious.AppPages.Host serves the
// shared components with sample data in memory. Every test has a list of its own.
test.use({ baseURL: process.env.E2E_APP_PAGES_URL ?? 'http://localhost:5243' });

const item = (page: Page, name: string) => page.locator('.shop-item', { hasText: name });
const group = (page: Page, department: string) => page.locator('.shop-group', { has: page.locator(`#shop-dept-${department}`) });

const open = async (page: Page, query = '') => {
  await page.goto(`/shopping${query}`);
  // The page is there before it answers taps; the host marks when it does.
  await expect(page.locator('[data-ready]')).toBeAttached();
};

test('Shopping: a tapped line moves to "Erledigt" and back, and the focus goes on to the next one', async ({ page }) => {
  await open(page);
  await expect(page.getByText('4 offen')).toBeVisible();

  await item(page, 'Milch').click();
  await expect(page.getByText('3 offen')).toBeVisible();
  await expect(group(page, 'dairy').locator('.shop-item', { hasText: 'Milch' })).toHaveCount(0);
  await expect(item(page, 'Quark')).toBeFocused();

  await page.getByText('Erledigt (1)').click();
  await expect(item(page, 'Milch')).toHaveAttribute('aria-pressed', 'true');
  await item(page, 'Milch').click();
  await expect(page.getByText('4 offen')).toBeVisible();
  await expect(group(page, 'dairy').locator('.shop-item', { hasText: 'Milch' })).toBeVisible();
  await expect(page.getByText(/^Erledigt \(/)).toHaveCount(0);
  await expect(item(page, 'Milch')).toBeFocused();
});

test('Shopping: ticking everything off ends with "Alles erledigt"', async ({ page }) => {
  await open(page);
  for (const [name, left] of [['Karotten', '3 offen'], ['Brot', '2 offen'], ['Milch', '1 offen']]) {
    await item(page, name).click();
    await expect(page.getByText(left)).toBeVisible();
  }
  await item(page, 'Quark').click();
  await expect(page.getByText('Alles erledigt')).toBeVisible();
  await expect(page.locator('summary', { hasText: 'Erledigt (4)' })).toBeFocused();
});

test('Shopping: after a tick, lines in new departments leave the focus in the field', async ({ page }) => {
  await open(page);
  await item(page, 'Karotten').click();
  await expect(item(page, 'Brot')).toBeFocused();

  const field = page.getByPlaceholder(/./);
  await field.fill('Erbsen');
  await page.getByLabel('Abteilung', { exact: true }).selectOption('produce');
  await field.press('Enter');
  await expect(group(page, 'produce').getByText('Erbsen')).toBeVisible();
  await expect(field).toBeFocused();

  await page.keyboard.type('Reis');
  await page.keyboard.press('Enter');
  await expect(item(page, 'Reis')).toBeVisible();
  await expect(item(page, 'Brot')).toHaveAttribute('aria-pressed', 'false');
  await expect(page.getByText('5 offen')).toBeVisible();
});

test('Shopping: an own line lands in the picked department, then field and picker start over', async ({ page }) => {
  await open(page);
  const field = page.getByPlaceholder(/./);
  const picker = page.getByLabel('Abteilung', { exact: true });
  await expect(picker).toBeHidden();

  await field.fill('Erbsen');
  await picker.selectOption('frozen');
  await page.locator('.shop-add__btn').click();
  await expect(group(page, 'frozen').getByText('Erbsen')).toBeVisible();
  await expect(field).toHaveValue('');
  await expect(picker).toBeHidden();

  // The next line must not inherit the department.
  await field.fill('Kerzen');
  await expect(picker).toHaveValue('');
  await field.press('Enter');
  await expect(group(page, 'other').getByText('Kerzen')).toBeVisible();
  await expect(page.getByText('6 offen')).toBeVisible();
});

test('Shopping: what the server refused is named until closed', async ({ page }) => {
  await open(page, '?refused=Reis');
  const notice = page.getByRole('alert').filter({ hasText: 'Nicht alles wurde übernommen' });
  await expect(notice).toContainText('Reis');
  await notice.getByRole('button', { name: 'Schließen' }).click();
  await expect(notice).toHaveCount(0);
});

test('Shopping: without a list the page says why and tries again', async ({ page }) => {
  await open(page, '?empty=true&trouble=ServerFailed');
  await expect(page.getByRole('alert')).toContainText('Der Server hat gerade ein Problem');
  await page.getByRole('button', { name: 'Nochmal versuchen' }).click();
  await expect(page.locator('.loading-shape')).toBeVisible();
  await expect(page.getByRole('alert')).toHaveCount(0);
});

const openSheet = async (page: Page, sheet: string) => {
  await page.goto(`/recipe-sheets/${sheet}`);
  await expect(page.locator('[data-ready]')).toBeAttached();
};

test('Recipe: its picture leads the page, a drawing stands in without one', async ({ page }) => {
  await openSheet(page, 'recipe?photo=/recipe-images/yellow-kartoffelgratin.jpg');
  const photo = page.getByRole('img', { name: 'Karottensuppe' });
  await expect(photo).toBeInViewport();
  await expect.poll(() => photo.evaluate((img: HTMLImageElement) => img.naturalWidth)).toBeGreaterThan(0);

  await openSheet(page, 'recipe');
  await expect(page.locator('.recipe-hero .empty-art')).toBeVisible();
  await expect(photo).toHaveCount(0);
});

test('Recipe: the note and missing portions lead to their sheets', async ({ page }) => {
  await openSheet(page, 'recipe?note=Mehr%20Zitrone');
  await page.getByRole('link', { name: 'Ändern' }).click();
  await expect(page.getByRole('heading', { name: 'Meine Notiz' })).toBeVisible();
  await page.goBack();
  await page.getByRole('link', { name: 'Portionen angeben' }).click();
  await expect(page.getByRole('heading', { name: 'Portionen im Rezept' })).toBeVisible();
});

test('Recipe: amounts as written say so, also where there is nothing to set', async ({ page }) => {
  await openSheet(page, 'recipe?nolink=true');
  await expect(page.getByText('Mengen wie im Rezept')).toBeVisible();
  await expect(page.getByRole('link', { name: 'Portionen angeben' })).toHaveCount(0);
});

test('Note sheet: what is typed is saved, and an existing note can be changed or deleted', async ({ page }) => {
  await openSheet(page, 'note');
  await expect(page.getByRole('button', { name: 'Notiz löschen' })).toHaveCount(0);
  await page.getByLabel('Meine Notiz').fill('Weniger Salz\nund Dill');
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByTestId('saved')).toHaveText(/Weniger Salz\s+und Dill/);

  await openSheet(page, 'note?note=Mehr%20Zitrone');
  await expect(page.getByLabel('Meine Notiz')).toHaveValue('Mehr Zitrone');
  await page.getByRole('button', { name: 'Notiz löschen' }).click();
  await expect(page.getByTestId('saved')).toHaveText('(removed)');
});

test('Note sheet: fast typing in the middle of a note loses nothing', async ({ page }) => {
  await openSheet(page, 'note?note=Anfang%20Ende');
  const note = page.getByLabel('Meine Notiz');
  await note.evaluate((field: HTMLTextAreaElement) => {
    field.focus();
    field.setSelectionRange(7, 7);
  });
  await page.keyboard.type('Mehr Salz, dazu etwas frischer Dill ');
  await expect(note).toHaveValue('Anfang Mehr Salz, dazu etwas frischer Dill Ende');
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByTestId('saved')).toHaveText('Anfang Mehr Salz, dazu etwas frischer Dill Ende');
});

test('Recipes: refused notes are shown as they were written', async ({ page }) => {
  await openSheet(page, 'refused');
  const notes = page.getByRole('alert').locator('.recipe-note__text');
  await expect(notes).toHaveCount(2);
  expect(await notes.first().innerText()).toBe('200 g Mehl\n2 Eier\nmehr Salz');
  await expect(notes.last()).toHaveText('Mehr Zitrone');
});

test('Portions sheet: a sync that changes the party leaves the typed number alone', async ({ page }) => {
  await openSheet(page, 'portions');
  const field = page.getByLabel('Portionen im Rezept');
  await field.fill('6');
  await page.getByRole('button', { name: 'Sync' }).click();
  await expect(page.getByTestId('portions-need')).toContainText('4,5');
  await expect(field).toHaveValue('6');
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByTestId('saved')).toHaveText('6');
});

test('Portions sheet: suggests what the table eats, saves the number and refuses an impossible one', async ({ page }) => {
  await openSheet(page, 'portions');
  const field = page.getByLabel('Portionen im Rezept');
  await expect(field).toHaveValue('3');
  await expect(page.getByTestId('portions-need')).toBeVisible();
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByTestId('saved')).toHaveText('3');

  await openSheet(page, 'portions?servings=4');
  await expect(field).toHaveValue('4');
  await field.fill('0');
  await page.getByRole('button', { name: 'Speichern' }).click();
  await expect(page.getByTestId('saved')).toHaveText('');
  await field.fill('6');
  await field.press('Enter');
  await expect(page.getByTestId('saved')).toHaveText('6');
});

const openScan = async (page: Page, query = '') => {
  await page.goto(`/shopping/scan${query}`);
  await expect(page.locator('[data-ready]')).toBeAttached();
};
const typeNumber = async (page: Page, number: string) => {
  await page.getByLabel('Oder Nummer eintippen').fill(number);
  await page.getByRole('button', { name: 'Prüfen', exact: true }).click();
};

test('Scan: the camera comes first, its product is rated per person and ticks its line off', async ({ page }) => {
  await openScan(page, '?camera=2000000000015');
  await expect(page.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
  const panel = page.locator('.verdict-panel');
  await expect(panel).toContainText('Passt nicht');
  await expect(panel.locator('.why__item')).toContainText('Tomate');
  await expect(panel.locator('.people__item', { hasText: 'Robin' })).toContainText('Passt');
  await expect(page.getByText(/Daten: Open Food Facts, Stand/)).toBeVisible();

  await page.getByRole('button', { name: 'Tomatensauce abhaken' }).click();
  await expect(page.getByText('Tomatensauce abgehakt.')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Tomatensauce abhaken' })).toHaveCount(0);

  // "Next product" reads again right away.
  await page.getByRole('button', { name: 'Nächstes Produkt' }).click();
  await expect(page.getByText('Wird bei Open Food Facts gesucht')).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Tomatensauce Demo' })).toBeVisible();
  await expect(page.getByText('Tomatensauce abgehakt.')).toHaveCount(0);
});

test('Scan: a typed number is checked, a wrong one stays for correction, a new product goes on the list', async ({ page }) => {
  await openScan(page);
  await expect(page.getByText('Kamera nicht verfügbar')).toBeVisible();
  await typeNumber(page, '2000000000023');
  await expect(page.getByRole('alert')).toContainText('Diese Nummer stimmt nicht.');
  await expect(page.getByLabel('Oder Nummer eintippen')).toHaveValue('2000000000023');

  await typeNumber(page, '2000 0000 0002 2');
  await expect(page.locator('.verdict-panel')).toContainText('Passt laut Liste');
  await page.getByRole('button', { name: 'Auf die Liste' }).click();
  await expect(page.getByRole('button', { name: 'Haferdrink abhaken' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Auf die Liste' })).toHaveCount(0);
});

test('Scan: a closed camera can be opened again, a failed one too, a refused one leaves the number field', async ({ page }) => {
  await openScan(page, '?camera=closed');
  await expect(page.getByRole('button', { name: 'Strichcode scannen' })).toBeVisible();
  await expect(page.getByText('Kamera nicht verfügbar')).toHaveCount(0);

  await openScan(page, '?camera=failed');
  await expect(page.getByText('Kamera nicht verfügbar')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Strichcode scannen' })).toBeVisible();

  await openScan(page, '?camera=refused');
  await expect(page.getByText('Kamera nicht erlaubt')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Strichcode scannen' })).toHaveCount(0);
});

test('Scan: lines nobody recognised or whose allergens nobody checked are named, never green', async ({ page }) => {
  await openScan(page, '?camera=2000000000046');
  const notice = page.getByRole('alert').filter({ hasText: 'Nicht sicher bewertbar' });
  await expect(notice).toContainText('Nicht erkannt: Würze');
  await expect(notice).toContainText('Allergene und Laktose nicht geprüft: Hefeextrakt');
  await expect(notice).toContainText('Prüfe das Etikett selbst.');
  await expect(page.locator('.verdict-panel')).toHaveCount(0);
});

test('Scan: a flavouring is open only for what the label need not name', async ({ page }) => {
  await openScan(page, '?camera=2000000000060');
  const notice = page.getByRole('alert').filter({ hasText: 'Nicht sicher bewertbar' });
  await expect(notice).toContainText('Muss nicht genauer auf dem Etikett stehen: Aroma');
  await expect(notice).toContainText('Frag beim Hersteller nach.');
  await expect(notice).not.toContainText('nicht geprüft');
});

test('Scan: a lactose-free product that does not fit still names the unchecked food, as open allergens only', async ({ page }) => {
  await openScan(page, '?camera=2000000000053');
  const panel = page.locator('.verdict-panel');
  await expect(panel).toContainText('Passt nicht');
  await expect(panel.locator('[data-scan-unchecked]')).toHaveText('Allergene nicht geprüft: Hefeextrakt');
});

test('Scan: an unknown product and a missing connection say so', async ({ page }) => {
  await openScan(page);
  await typeNumber(page, '2000000000039');
  await expect(page.getByText('Produkt nicht gefunden')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Auf die Liste' })).toHaveCount(0);

  await page.getByRole('button', { name: 'Nächstes Produkt' }).click();
  await typeNumber(page, '4006381333931');
  await expect(page.getByText('Ohne Verbindung kann ich keine Produkte nachschlagen.')).toBeVisible();
  await expect(page.getByLabel('Oder Nummer eintippen')).toHaveValue('4006381333931');
});

const openWeek = async (page: Page, path = '/week') => {
  await page.goto(path);
  await expect(page.locator('[data-ready]')).toBeAttached();
};
const weekDay = (page: Page, name: string) => page.getByRole('region', { name: new RegExp(`^${name}`) });

test('Week: a free evening asks for a recipe, which lands on that day', async ({ page }) => {
  await openWeek(page);
  await weekDay(page, 'Samstag').getByRole('link', { name: 'Abendessen' }).click();
  await expect(page.getByRole('heading', { name: 'Für Samstag' })).toBeVisible();
  await page.getByRole('searchbox').fill('gratin');
  await expect(page.locator('.row')).toHaveCount(1);
  await page.locator('.row', { hasText: 'Kartoffelgratin' }).click();
  await page.getByRole('button', { name: 'Einplanen' }).click();
  await expect(weekDay(page, 'Samstag')).toContainText('Kartoffelgratin');
  await expect(weekDay(page, 'Samstag').getByRole('link', { name: 'Abendessen', exact: true })).toHaveCount(0);
});

test('Week: a dish moves to another day and meal, and can be removed', async ({ page }) => {
  await openWeek(page);
  await page.getByRole('link', { name: 'Mehr für Forelle aus dem Ofen' }).click();
  await expect(page.getByRole('button', { name: 'Verschieben' })).toBeDisabled();
  await page.getByRole('combobox', { name: 'Tag', exact: true }).selectOption('2026-12-26');
  await page.getByRole('combobox', { name: 'Mahlzeit' }).selectOption('Lunch');
  await page.getByRole('button', { name: 'Verschieben' }).click();
  await expect(weekDay(page, 'Samstag')).toContainText('Forelle aus dem Ofen');
  await expect(weekDay(page, 'Samstag')).toContainText('Mittagessen');
  await expect(weekDay(page, 'Freitag')).not.toContainText('Forelle');

  await page.getByRole('link', { name: 'Mehr für Forelle aus dem Ofen' }).click();
  await page.getByRole('button', { name: 'Forelle aus dem Ofen aus dem Plan entfernen' }).click();
  await expect(weekDay(page, 'Samstag')).toBeVisible();
  await expect(page.getByText('Forelle aus dem Ofen')).toHaveCount(0);
});

test('Week: what was cooked today is in the diary after one tap', async ({ page }) => {
  await openWeek(page);
  await weekDay(page, 'Mittwoch').getByRole('link', { name: 'Mehr für Karottensuppe' }).click();
  await page.getByRole('button', { name: 'Gekocht: Karottensuppe ins Tagebuch eintragen' }).click();
  await expect(page.getByRole('status')).toHaveText('Im Tagebuch');
});

test('Week: the chip of a day that is over opens the fold at that day', async ({ page }) => {
  await openWeek(page);
  await page.getByRole('link', { name: 'Mo 21' }).click();
  await expect(weekDay(page, 'Montag')).toBeInViewport();
  await expect(page.getByText('Kartoffelgratin')).toBeVisible();
});

test('Week: the days that are over are folded away, and the arrows change the week', async ({ page }) => {
  await openWeek(page);
  await expect(page.getByText('Kartoffelgratin')).toBeHidden();
  await page.getByText('2 Tage vorbei').click();
  await expect(page.getByText('Kartoffelgratin')).toBeVisible();
  await page.getByRole('link', { name: 'Nächste Woche' }).click();
  await expect(page.getByText('Diese Woche ist noch frei')).toBeVisible();
  await page.getByRole('link', { name: 'Zu dieser Woche' }).click();
  await expect(page.getByText('Forelle aus dem Ofen')).toBeVisible();
});

const openDiary = async (page: Page, path = '/diary') => {
  await page.goto(path);
  await expect(page.locator('[data-ready]')).toBeAttached();
};
const day = (page: Page, name: string) => page.locator('.diary-day', { has: page.getByRole('heading', { name }) });

test('Diary: "Gut" marks today, and an earlier day gets its answer with one tap', async ({ page }) => {
  await openDiary(page);
  const good = page.getByRole('button', { name: 'Gut', exact: true });
  await expect(good).toHaveAttribute('aria-pressed', 'false');
  await good.click();
  await expect(good).toHaveAttribute('aria-pressed', 'true');
  await expect(day(page, 'Heute').locator('.tried__state--ok')).toHaveText('Ohne Beschwerden');

  const yesterday = day(page, 'Montag');
  await yesterday.getByRole('button', { name: /ohne Beschwerden/i }).click();
  await expect(yesterday.locator('.tried__state--ok')).toBeVisible();
  await expect(yesterday.getByRole('button', { name: /ohne Beschwerden eintragen/i })).toHaveCount(0);
  await expect(page.locator('.diary__days')).toBeFocused();
});

test('Diary: a deleted entry goes, earlier days come on request', async ({ page }) => {
  await openDiary(page);
  const more = page.getByRole('button', { name: 'Mehr zu Käsebrot' });
  const size = (await more.boundingBox())!;
  expect(Math.min(size.width, size.height)).toBeGreaterThanOrEqual(44);
  await more.click();
  const remove = page.getByRole('button', { name: 'Eintrag entfernen: Käsebrot' });
  await expect(remove).toBeVisible();
  // It opens right at its button, not somewhere on the page.
  const menu = page.locator('.more-menu:popover-open');
  await expect.poll(() => menu.evaluate(el => getComputedStyle(el).transform)).toBe('none');
  const m = (await menu.boundingBox())!;
  expect(Math.min(Math.abs(m.y - (size.y + size.height)), Math.abs(m.y + m.height - size.y))).toBeLessThan(16);
  // A menu, not a sheet: Escape (or a tap outside) closes it.
  await page.keyboard.press('Escape');
  await expect(remove).toBeHidden();
  await expect(day(page, 'Montag').locator('.diary-item__title', { hasText: 'Käsebrot' })).toBeVisible();

  await more.click();
  await remove.click();
  await expect(page.getByText('Käsebrot')).toHaveCount(0);
  await expect(page.locator('.diary__days')).toBeFocused();

  await expect(page.getByText('Alte Mahlzeit')).toHaveCount(0);
  await page.locator('.diary__older').click();
  await expect(page.locator('.diary-item__title', { hasText: 'Alte Mahlzeit' })).toBeVisible();
  await expect(page.locator('.diary__older')).toHaveCount(0);
});

const healthSheet = async (page: Page, query = '') => {
  await openDiary(page, `/diary${query}`);
  await page.getByRole('button', { name: 'Mehr zu Kürbissuppe' }).click();
  return page.getByRole('dialog', { name: 'Kürbissuppe' });
};

test('Diary: a meal goes to Apple Health and out again, the sheet stays open', async ({ page }) => {
  const sheet = await healthSheet(page);
  await sheet.getByRole('button', { name: 'Zu Apple Health' }).click();
  const remove = sheet.getByRole('button', { name: 'Aus Apple Health entfernen' });
  await expect(remove).toBeFocused();
  await expect(sheet.getByRole('status')).toHaveText('In Apple Health');

  await remove.click();
  await expect(sheet.getByRole('button', { name: 'Zu Apple Health' })).toBeFocused();
  await expect(sheet.getByRole('status')).toBeEmpty();
  // A menu, not a sheet: Escape (or a tap outside) closes it.
  await page.keyboard.press('Escape');

  // Without nutrition values there is nothing to hand over.
  await page.getByRole('button', { name: 'Mehr zu Käsebrot' }).click();
  const other = page.getByRole('dialog', { name: 'Käsebrot' });
  await expect(other.getByRole('button', { name: 'Eintrag entfernen: Käsebrot' })).toBeVisible();
  await expect(other.getByText('Apple Health')).toHaveCount(0);
});

for (const [answer, text] of [['Refused', /Erlaube DAOlicious in Apple Health/], ['Failed', /nicht geklappt/]] as const) {
  test(`Diary: Apple Health answers "${answer}": the sheet says so and the row stays`, async ({ page }) => {
    const sheet = await healthSheet(page, `?health=${answer}`);
    await sheet.getByRole('button', { name: 'Zu Apple Health' }).click();
    await expect(sheet.getByRole('status')).toHaveText(text);
    await expect(sheet.getByRole('button', { name: 'Zu Apple Health' })).toBeFocused();
  });
}

test('Diary: complaints need a kind, then stand in the timeline and end "Gut"', async ({ page }) => {
  await openDiary(page);
  await page.getByRole('button', { name: 'Mit Beschwerden' }).click();
  const save = page.getByRole('button', { name: 'Eintragen', exact: true });
  await save.click();
  await expect(page.getByText('Tippe an, was du spürst.')).toBeVisible();

  await page.getByText('Übelkeit', { exact: true }).click();
  await expect(page.getByText('Tippe an, was du spürst.')).toHaveCount(0);
  await page.getByText('Stark', { exact: true }).click();
  await page.getByLabel('Notiz (freiwillig)').fill('nach dem Essen');
  await save.click();

  const entry = day(page, 'Heute').locator('.diary-item--complaint');
  await expect(entry).toContainText('Übelkeit');
  await expect(entry).toContainText('Stark');
  await expect(entry).toContainText('nach dem Essen');
  await expect(page.getByRole('button', { name: 'Gut', exact: true })).toBeDisabled();
});

test('Diary: a meal is a planned dish or a typed text, at the time somebody picks', async ({ page }) => {
  await openDiary(page, '/diary/meal');
  await page.getByLabel('Was hast du gegessen?').fill('Apfel');
  await page.getByLabel('Wann').fill('2026-12-21T08:15');
  await page.getByRole('button', { name: 'Eintragen', exact: true }).click();
  const apple = day(page, 'Montag').locator('.diary-item', { hasText: 'Apfel' });
  await expect(apple).toContainText('08:15');

  await openDiary(page, '/diary/meal');
  await page.getByRole('button', { name: 'Kürbissuppe' }).click();
  await expect(day(page, 'Heute').locator('.diary-item', { hasText: 'Kürbissuppe' })).toHaveCount(2);
});

test('Diary: a refused entry is named and says to log it again', async ({ page }) => {
  await openDiary(page, '/diary?refused=Kopfschmerzen');
  const notice = page.getByRole('alert').filter({ hasText: 'Nicht alles wurde übernommen' });
  await expect(notice).toContainText('Kopfschmerzen');
  await expect(notice).toContainText('Trag es nochmal ein.');
  await notice.getByRole('button', { name: 'Schließen' }).click();
  await expect(notice).toHaveCount(0);
});

test('Diary: another person has a diary of their own', async ({ page }) => {
  await openDiary(page);
  await expect(page.getByText('Nur du siehst dieses Tagebuch.')).toBeVisible();
  await page.getByRole('link', { name: 'Robin' }).click();
  await expect(page.getByText('Wie geht es dir heute, Robin?')).toBeVisible();
  await expect(page.getByText('Noch keine Einträge')).toBeVisible();
});
