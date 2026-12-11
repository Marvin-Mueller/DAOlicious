import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';

// "Hat der Ersatz geklappt?" (wish 36c): one row per substitute the party cooks with, inside the
// "Wie war's?" card, so after cooking there is one place to answer (recipe page and cooking mode). For the demo household (histamine and lactose) only coconut milk works for the
// crème fraîche, so after a "no" it is still the substitute (learning only reorders, it never
// hides the only one that works) and the traffic light stays. Which substitute moves up when
// several work is covered by SubstituteExperienceTests. Runs in the second household of
// scripts/e2e.sh (project "handy-fresh"): no spec of the shared demo household sees the answer.

test('Substitute worked: the answer shows, the only working substitute stays, the light stays', async ({ page }) => {
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  // The cooking mode's last screen asks the open substitute in the same card as "Wie war's?".
  await page.goto('/recipe/yellow-pasta-cremefraiche/kochen');
  await expect(page.locator('#vertragen-jetzt #ersatz-geklappt .tried__row')).toHaveCount(1);
  await expect(page.locator('#ersatz-geklappt')).toHaveCount(1);

  await page.goto('/recipe/yellow-pasta-cremefraiche');
  await page.locator('#vertragen .tried__summary').click(); // "Wie war's?" is folded on the recipe page
  const card = page.locator('#vertragen');
  await expect(card.getByRole('heading', { level: 2, name: 'Wie war’s?' })).toBeVisible();
  const section = card.locator('#ersatz-geklappt');
  await expect(section.getByRole('heading', { level: 3, name: 'Hat der Ersatz geklappt?' })).toBeVisible();
  await expect(page.locator('#ersatz-geklappt')).toHaveCount(1);
  const row = section.getByRole('form', { name: 'Hat Kokosmilch (vollfett) statt Crème fraîche geklappt?' });
  await expect(row).toBeVisible();
  await expect(section.locator('.tried__row')).toHaveCount(1);
  const verdict = await page.locator('.verdict-panel').first().getAttribute('class');
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => row.getByRole('button', { name: 'Nein' }).click());

  await expect(row.getByRole('button', { name: 'Nein' })).toHaveAttribute('aria-pressed', 'true');
  await expect(section.locator('.tried__row')).toHaveCount(1);
  await expect(section.locator('.tried__row')).toContainText('Hat nicht geklappt');
  await expect(page.locator('.ingredients__item', { hasText: 'Kokosmilch' }).first()).toBeVisible();
  expect(await page.locator('.verdict-panel').first().getAttribute('class')).toBe(verdict);

  // A second tap the same day replaces the answer.
  await afterPost(page, () => row.getByRole('button', { name: 'Ja' }).click());
  await expect(row.getByRole('button', { name: 'Ja' })).toHaveAttribute('aria-pressed', 'true');
  await expect(row.getByRole('button', { name: 'Nein' })).toHaveAttribute('aria-pressed', 'false');
  await expect(section.locator('.tried__row')).toContainText('Hat geklappt');
  await expectNoHorizontalScroll(page);

  // Answered: the cooking mode no longer asks about it.
  await page.goto('/recipe/yellow-pasta-cremefraiche/kochen');
  await expect(page.locator('#ersatz-geklappt')).toHaveCount(0);
  expect(errors).toEqual([]);
});
