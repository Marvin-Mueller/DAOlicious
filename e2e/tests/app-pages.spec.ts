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
