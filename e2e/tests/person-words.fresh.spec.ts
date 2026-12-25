import { test, expect, expectNoHorizontalScroll } from './fixtures';

// A new person from a sentence: proposals with their words, the open part only sent on a tap, and
// nothing saved before the confirmation. The job runs for real with the fixed answer of scripts/e2e.sh.
test('Describe a person: proposals are confirmed one by one', { tag: '@ingest' }, async ({ page }) => {
  test.setTimeout(120_000);
  const name = `Worte ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  await page.locator('#person-words').fill('Laktoseintoleranz und isst vegetarisch. Verträgt Haselnüsse. Reagiert auf Haselnüsschen aber nur im Frühling');
  await page.locator('form.person-words button[type="submit"]').first().click();

  await expect(page).toHaveURL(/\/profile\/words\/[0-9a-f]{32}$/);
  await expect(page.locator('input[value="lactose"][name="pick"]')).toBeChecked();
  await expect(page.locator('input[value="diet:Vegetarian"][name="pick"]')).toBeChecked();
  // Sounds tolerated, but only a person can say so: it starts on and asks to be checked.
  await expect(page.locator('input[value="trait:Hazelnut"][name="pick"]')).toBeChecked();
  await expect(page.getByText('„Verträgt Haselnüsse“')).toBeVisible();
  await expect(page.getByText('Nicht ganz verstanden')).toBeVisible();
  await expect(page.getByText('(Anthropic, USA)')).toBeVisible();
  await expectNoHorizontalScroll(page);

  // Switched off before the rest is read: it stays off.
  await page.locator('label.toggle', { has: page.locator('input[value="diet:Vegetarian"]') }).click();
  await page.locator('#name').fill(name);
  await page.getByRole('button', { name: 'Von Claude lesen lassen' }).click();
  await expect(page.getByText('Nicht übernommen')).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('input[value="trait:Hazelnut"][name="pick"]')).toBeChecked();
  await expect(page.locator('input[value="diet:Vegetarian"][name="pick"]')).not.toBeChecked();
  await expect(page.locator('#name')).toHaveValue(name);

  await page.getByRole('button', { name: 'Person hinzufügen' }).click();
  await expect(page).toHaveURL(/\/profile\/person\/.+\?words=open$/);
  await expect(page.getByTestId('person-row-intolerances')).toContainText('Laktose');
  await expect(page.getByTestId('person-row-allergies')).toContainText('Haselnüsse');
  await page.locator('form[action="/profile/delete"] button').click();
  await expect(page.locator('a.row', { hasText: name })).toHaveCount(0);
});
