import { test, expect, expectNoHorizontalScroll, afterInstant, savePerson } from './fixtures';
import { deletePerson } from './diary-person';

// Stars per person (docs/features/rating.md): one tap on the fourth star stores it, the words say
// "gern wieder", the same star again clears it; the cooking mode's last screen stores them too,
// and the sort "Meiste Sterne" brings the rated recipe up. Fresh household, so the shared demo
// people and "Today for" stay as they are.
test('Recipe: stars per person on the recipe page, in the cooking mode and as a sort', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const name = `Stern ${Date.now() % 100000}`;
  await page.goto('/profile/person/new');
  const form = page.locator('form[action="/profile/save"]');
  await form.locator('input[name=name]').fill(name);
  // Outside the household, so the chip below adds them to "Today for" instead of taking them out.
  await form.locator('input[name=household]').uncheck({ force: true });
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile(\?|$)/);
  await page.goto('/profile');
  await page.locator('a[href^="/profile/person/"]', { hasText: name }).click();
  const id = decodeURIComponent(page.url().split('/').pop()!);
  try {

    // "Today for" the household plus this person, as tapping the chip would do.
    const recipe = 'yellow-kartoffelgratin';
    await page.goto(`/for/choose?person=${encodeURIComponent(id)}&returnUrl=%2Frecipe%2F${recipe}`);
    await page.locator('#vertragen .fold__summary').click(); // "Wie war's?" is folded on the recipe page
    const stars = page.locator(`form.star-row:has(input[name=personId][value="${id}"])`);
    await stars.scrollIntoViewIfNeeded();
    await expect(stars).toContainText('Wie hat es geschmeckt?');
    await expectNoHorizontalScroll(page);

    await afterInstant(page, () => stars.getByRole('button', { name: `4 von 5 Sternen für ${name}` }).click());
    await expect(stars.getByRole('button', { name: `4 von 5 Sternen für ${name}` })).toHaveAttribute('aria-pressed', 'true');
    await expect(stars.locator('.star-row__star--on')).toHaveCount(4);
    await expect(stars).toContainText('gern wieder');
    await expect(stars).toBeInViewport();

    // The chosen star again clears it.
    await afterInstant(page, () => stars.getByRole('button', { name: `4 von 5 Sternen für ${name}` }).click());
    await expect(stars.locator('.star-row__star--on')).toHaveCount(0);
    await expect(stars).toContainText('Wie hat es geschmeckt?');

    // The cooking mode's last screen: "did not taste good" for this person, everybody else liked it.
    await page.goto(`/recipe/${recipe}/cook`);
    const lastId = await page.locator('[data-step]').last().getAttribute('id');
    await page.goto(`/recipe/${recipe}/cook#${lastId}`);
    const last = page.locator(`#${lastId}`);
    await last.getByText('Nicht ganz').click();
    await last.getByRole('group', { name: 'Hat nicht geschmeckt' }).locator('.chip', { hasText: name }).click();
    await expectNoHorizontalScroll(page);
    await last.getByRole('button', { name: 'Fertig', exact: true }).click();
    await expect(page).toHaveURL(/\?cooked=/);
    const cooked = page.url();
    await page.locator('#vertragen .fold__summary').click();
    await expect(stars.locator('.star-row__star--on')).toHaveCount(2);
    await expect(stars).toContainText('lieber nicht wieder');

    // Sort "Meiste Sterne": the only rated recipe comes first.
    await page.goto('/recipes?sort=sterne');
    await expect(page.locator('.recipe-list a.row').first()).toHaveAttribute('href', `/recipe/${recipe}`);

    // The other people's answers go again, for the specs after this one.
    await page.goto(cooked);
    await page.locator('.notice--undo').getByRole('button', { name: 'Rückgängig' }).click();
    await expect(page).not.toHaveURL(/cooked=/);
  } finally {
    await deletePerson(page, id);
  }
});
