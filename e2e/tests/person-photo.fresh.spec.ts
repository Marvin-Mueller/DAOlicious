import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { deletePerson, ownPerson } from './diary-person';

// Profile photos (docs/design/README.md, "Avatar" and "Person head"): the chosen photo is sent at
// once, stays beside whatever is being typed, and shows wherever the person stands.

// A 2 x 2 px PNG: enough for the browser to shrink and the server to check.
const png = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAEElEQVR4nGM4UaEBRAwQCgAp7gWhjAnOiAAAAABJRU5ErkJggg==',
  'base64');

test('Opened with a sheet: what was typed in it survives a new photo, and the sheet stays closed', async ({ page }) => {
  const { personId } = await ownPerson(page, 'Blattperson');
  try {
    await page.goto(`/profile/person/${personId}?sheet=person-own`);
    const own = page.locator('#person-own');
    await expect(own).toBeVisible();
    const word = own.locator('[data-chip-input-field]').last();
    await word.fill('Avocado');
    await word.press('Enter');
    const kept = own.locator('.chip-input__chip', { hasText: 'Avocado' });
    await expect(kept).toHaveCount(1);
    await own.locator('.settings-sheet__close').click();
    await expect(own).toBeHidden();

    await page.locator('.person-photo__change').click();
    await page.locator('#person-photo input[type=file]').last().setInputFiles({ name: 'ich.png', mimeType: 'image/png', buffer: png });
    await expect(page.locator('.person-head .avatar__photo')).toHaveCount(1);
    await expect(kept).toHaveCount(1);
    await expect(own).toBeHidden();
  } finally {
    await deletePerson(page, personId);
  }
});

test('A person gets a photo, keeps what is being typed, and loses the photo again', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const { personId } = await ownPerson(page, 'Fotoperson');
  try {
    await page.goto(`/profile/person/${personId}`);
    const head = page.locator('.person-head');
    const name = page.locator('.person-form input[name=name]');
    await expect(head.locator('.avatar__photo')).toHaveCount(0);
    await name.fill('Fotoperson neu');

    await head.getByRole('button', { name: 'Foto hinzufügen' }).click();
    const sheet = page.locator('#person-photo');
    await expect(sheet).toBeVisible();
    await expect(sheet.getByText('Foto entfernen')).toHaveCount(0);
    await sheet.locator('input[type=file]').last().setInputFiles({ name: 'ich.png', mimeType: 'image/png', buffer: png });

    await expect(head.locator('.avatar__photo')).toHaveCount(1);
    await expect(sheet).toBeHidden();
    await expect(name).toHaveValue('Fotoperson neu');
    const url = await head.locator('.avatar__photo').evaluate(e => /url\("?([^")]+)"?\)/.exec(getComputedStyle(e).backgroundImage)![1]);
    expect(url).toMatch(/\/profile\/photo\/[0-9a-f]{32}\.jpg$/);
    expect((await page.request.get(url)).headers()['content-type']).toBe('image/jpeg');
    await expectNoHorizontalScroll(page);

    await page.goto('/profile');
    await expect(page.locator('.settings-row', { hasText: 'Fotoperson' }).locator('.avatar__photo')).toHaveCount(1);
    await page.goto('/');
    await expect(page.locator('.person-pick', { hasText: 'Fotoperson' }).locator('.avatar__photo')).toHaveCount(1);

    await page.goto(`/profile/person/${personId}`);
    await head.getByRole('button', { name: 'Foto ändern' }).click();
    await sheet.getByRole('button', { name: 'Foto entfernen' }).click();
    await expect(head.locator('.avatar__photo')).toHaveCount(0);
    await expect(head.getByRole('button', { name: 'Foto hinzufügen' })).toBeVisible();
    expect(errors).toEqual([]);
  } finally {
    await deletePerson(page, personId);
  }
});
