import { test, expect, expectNoHorizontalScroll, afterPost , savePerson, openPersonSheet } from './fixtures';
import { deletePerson, formPost } from './diary-person';

// "Für dieses Rezept nehmen" (docs/features/substitutes.md decision 7): in the substitute sheet,
// another substitute that fits the party is kept for this recipe; the "why" row, the ingredient
// list and the traffic light follow, and "Wieder den Vorschlag nehmen" goes back. A person who
// avoids nightshades joins "Today for", so the potatoes of the gratin get two substitutes that
// fit. Fresh household: the pick and the person must not leak into the shared demo specs.
test('Substitute sheet: pick another substitute for this recipe and go back', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  const name = `Ersatz ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  await form.locator('input[name=name]').fill(name);
  await form.locator('input[name=household]').uncheck({ force: true });
  await openPersonSheet(page, 'allergies');
  await page.locator('details.traits__all .more__summary').click();
  await page.locator('label.chip', { has: page.locator('input[name="avoid"][value="Nightshades"]') }).click();
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile(\?|$)/);
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  const id = page.url().split('/').pop()!;
  let original = '';

  try {
    await page.goto(`/for/choose?person=${id}&returnUrl=%2Frecipe%2Fyellow-kartoffelgratin`);
    // The reason sits in the line's sheet: the "i" beside the potatoes opens it.
    await page.locator('.ingredients__item', { hasText: 'Kartoffeln' }).locator('.ingredients__why').click();
    const row = page.locator('.why-sheet .why__item', { hasText: 'Kartoffeln' });
    const opener = row.locator('.swap-link');
    const suggested = (await opener.textContent())!.trim();
    const verdict = await page.locator('.verdict-panel').first().getAttribute('class');

    await opener.click();
    const sheet = page.locator(`#${await opener.getAttribute('popovertarget')}`);
    await expect(sheet).toBeVisible();
    const pick = sheet.getByTestId('swap-pick').first();
    await expect(pick).toBeVisible();
    original = await sheet.locator('input[name=original]').first().inputValue();
    // The button names its substitute for screen readers: "Für dieses Rezept nehmen: Knollensellerie".
    const other = (await pick.textContent())!.split(':').pop()!.trim();
    expect(other).not.toBe(suggested);
    await expectNoHorizontalScroll(page);

    await afterPost(page, () => pick.click());

    await expect(row.locator('.swap-link')).toHaveText(other);
    expect(await page.locator('.verdict-panel').first().getAttribute('class')).toBe(verdict);
    await row.locator('.swap-link').click();
    const picked = page.locator(`#${await row.locator('.swap-link').getAttribute('popovertarget')}`);
    await expect(picked).toBeVisible();
    await expect(picked).toContainText('Für dieses Rezept gewählt.');
    await expectNoHorizontalScroll(page);

    await afterPost(page, () => picked.getByTestId('swap-unpick').click());
    await expect(row.locator('.swap-link')).toHaveText(suggested);
  } finally {
    // A failed try must not leave its pick for the retry.
    if (original) {
      await formPost(page)('/recipes/choose-substitute', { recipeId: 'yellow-kartoffelgratin', original, substitute: '' });
    }
    await deletePerson(page, decodeURIComponent(id));
  }
  expect(errors).toEqual([]);
});
