import { test, expect, expectNoHorizontalScroll, afterPost, savePerson, openPersonSheet } from './fixtures';
import { ownPerson } from './diary-person';

// "Tolerated up to X g" changed in place on the person page (docs/features/personal-thresholds.md):
// the stepper under "Verträgt trotzdem" steps the grams, saving keeps them, an emptied field
// means "in any amount". A person of its own, deleted at the end.

test('Tolerated amount: the stepper changes the grams and an empty field means any amount', async ({ page }, info) => {
  // Phone and desktop run at the same time against the same household: a name of their own each.
  const { personId, post } = await ownPerson(page, `Menge ${info.project.name}`, { tolerated: 'Parmesan', toleratedUpTo: '10:Parmesan' });
  try {
    await page.goto(`/profile/person/${personId}`);
    await openPersonSheet(page, 'own');
    const amounts = page.getByTestId('tolerated-amounts');
    const grams = amounts.getByLabel('Parmesan', { exact: true });
    await expect(grams).toHaveValue('10');
    await expect(page.locator('.chip-input__chip', { hasText: 'Parmesan · bis 10 g' })).toBeVisible();

    // Plus goes up in steps of 5, minus in steps of 1 at 10 g and below.
    await amounts.getByRole('button', { name: 'Parmesan: mehr' }).click();
    await expect(grams).toHaveValue('15');
    await amounts.getByRole('button', { name: 'Parmesan: weniger' }).click();
    await amounts.getByRole('button', { name: 'Parmesan: weniger' }).click();
    await expect(grams).toHaveValue('9');
    await amounts.getByRole('button', { name: 'Parmesan: mehr' }).click();
    await amounts.getByRole('button', { name: 'Parmesan: mehr' }).click();
    await expect(grams).toHaveValue('15');
    await expectNoHorizontalScroll(page);

    // A typed amount stays within the stepper's bounds.
    await grams.fill('6000');
    await grams.blur();
    await expect(grams).toHaveValue((await grams.getAttribute('max')) ?? '5000');
    // An invalid amount that slipped past (no change event) opens its closed sheet on "Speichern"
    // instead of blocking the save without a word.
    await grams.evaluate(el => { (el as HTMLInputElement).value = '0'; });
    await savePerson(page);
    await expect(page.locator('#person-own')).toBeVisible();
    await grams.fill('15');

    await afterPost(page, () => savePerson(page));
    await page.goto(`/profile/person/${personId}`);
    await openPersonSheet(page, 'own');
    await expect(page.locator('.chip-input__chip', { hasText: 'Parmesan · bis 15 g' })).toBeVisible();
    await expect(page.getByTestId('tolerated-amounts').getByLabel('Parmesan', { exact: true })).toHaveValue('15');

    // Emptied: Parmesan stays tolerated, now in any amount.
    await page.getByTestId('tolerated-amounts').getByLabel('Parmesan', { exact: true }).fill('');
    await afterPost(page, () => savePerson(page));
    await page.goto(`/profile/person/${personId}`);
    await expect(page.getByTestId('tolerated-amounts')).toHaveCount(0);
    await openPersonSheet(page, 'own');
    const chip = page.locator('.chip-input__chip', { hasText: 'Parmesan' });
    await expect(chip).toBeVisible();
    await expect(chip).not.toContainText('bis');
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});
