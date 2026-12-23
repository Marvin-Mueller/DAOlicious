import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import { deletePerson, formPost, ownPerson } from './diary-person';

// Both tests use the demo pasta, and the pick is household state: one after the other.
test.describe.configure({ mode: 'serial' });

// "One pot, two portions" (docs/features/split-portion.md, ADR 0076): with someone at the table who
// eats everything, the crème fraîche of the demo pasta concerns only the person who avoids lactose, and it
// goes in at step 4, so the "why?" sheet offers to take that portion out before, with the substitute
// that works for that person only (lactose-free; the others keep the original). Fresh household;
// both added people are deleted at the end, because other fresh specs count the people.
test('Recipe: the why sheet offers to take one portion out before a late line', { tag: '@ingest' }, async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');

  const suffix = Date.now() % 100000;
  const robin = `Laktose ${suffix}`;
  const alex = `Alles ${suffix}`;
  const { personId: robinId } = await ownPerson(page, robin, { lactose: 'true' });
  const { personId: alexId } = await ownPerson(page, alex);
  try {
    // Today for exactly these two, by id (other fresh specs add people in parallel).
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${robinId},${alexId}`), url: page.url() }]);
    await page.goto('/recipe/yellow-pasta-cremefraiche');

    // Tap the ingredient's "i", as a person would.
    await page.getByRole('button', { name: 'Warum Crème fraîche?' }).first().click();
    const sheet = page.locator('.why-sheet:popover-open');
    await expect(sheet).toBeVisible();
    const offer = sheet.locator('[data-split-offer]');
    await expect(offer).toContainText(`Oder: die Portion für ${robin} vor Schritt 4 abnehmen.`);
    await expect(offer).toContainText(`Für ${robin}: Laktosefreie Crème fraîche statt Crème fraîche.`);
    await expect(offer).not.toContainText(alex);
    await expectNoHorizontalScroll(page);
  } finally {
    await deletePerson(page, robinId);
    await deletePerson(page, alexId);
  }
});

// "Take a portion out" picked for a recipe (docs/features/split-portion.md): in the "why?"
// sheet of the demo pasta's crème fraîche, "So machen" keeps the split for this recipe; the adapted
// ingredient list then shows the crème fraîche for the others plus the portion with its substitute,
// the shopping list buys both, and "Wieder für alle gleich" goes back. Fresh household: the pick,
// the list and the people must not leak into the shared demo specs.
test('Recipe: take a portion out for this recipe, list and shopping follow', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  test.setTimeout(90_000); // eight page loads and posts, slower on CI runners
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  const suffix = Date.now() % 100000;
  const robin = `Laktose ${suffix}`;
  const alex = `Alles ${suffix}`;
  const { personId: robinId } = await ownPerson(page, robin, { lactose: 'true' });
  const { personId: alexId } = await ownPerson(page, alex);
  const recipeId = 'yellow-pasta-cremefraiche';
  // A retry after a timeout starts from the suggestion again, whatever the first attempt kept.
  await formPost(page)('/recipes/choose-split', { recipeId, original: 'crème fraîche', split: 'false' });
  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${robinId},${alexId}`), url: page.url() }]);
    await page.goto(`/recipe/${recipeId}`);
    const line = page.locator('[data-split-line]');
    await expect(line).toHaveCount(0);

    await page.locator('.ingredients__item', { hasText: 'Crème fraîche' }).locator('.ingredients__why').click();
    const sheet = page.locator('.why-sheet:popover-open');
    await expect(sheet.locator('[data-split-offer]')).toBeVisible();
    await expectNoHorizontalScroll(page);
    await afterPost(page, () => sheet.getByTestId('split-pick').click());

    await expect(line).toContainText(`ohne die Portion für ${robin}`);
    await expect(line.locator('.ingredients__portion')).toContainText(`Für ${robin}:`);
    await expect(line.locator('.ingredients__portion')).toContainText('statt Crème fraîche');
    await expectNoHorizontalScroll(page);

    // The sheet stays open after the pick; close it to reach the dock's list button.
    await page.keyboard.press('Escape');
    await expect(page.locator('.why-sheet:popover-open')).toHaveCount(0);
    await afterPost(page, () => page.locator('button[form="shop-cta"]').first().click());
    await page.goto('/shopping');
    const items = page.locator('.shop-item, li', { hasText: /Crème fraîche/ });
    await expect(items.filter({ hasText: `statt Crème fraîche, für ${robin}` }).first()).toBeVisible();

    // The cooking mode says it at step 4, before the step's text, and only there.
    await page.goto(`/recipe/${recipeId}/cook`);
    const prepared = page.locator('#schritt-0 .shop-item', { hasText: 'Crème fraîche' });
    await expect(prepared.locator('[data-cook-portion-line]')).toContainText(`Für ${robin}:`);
    const current = page.locator('.cook-step.is-current');
    const note = current.locator('[data-cook-portion]');
    // A long step takes several screens, so go by the label, not by the screen's number.
    for (let screen = 1; !await current.locator('.cook-step__label', { hasText: 'Schritt 4' }).count(); screen++) {
      await expect(note).toHaveCount(0);
      await current.locator('[data-cook-go]').last().click();
      await expect(page.locator(`#schritt-${screen}`)).toHaveClass(/is-current/);
    }
    await expect(note).toHaveCount(1);
    await expect(note).toBeInViewport();
    await expect(note).toContainText(`Die Portion für ${robin} abnehmen, bevor Crème fraîche dazukommt.`);
    await expect(current.locator('.cook-step__text mark')).toHaveCount(0);
    await expectNoHorizontalScroll(page);
    // The portion's substitute opens its sheet from the line.
    await current.locator('.cook-swap__open').first().click();
    await expect(page.locator('.swap-sheet:popover-open')).toContainText('Laktosefreie Crème fraîche');
    await page.keyboard.press('Escape');

    await page.goto(`/recipe/${recipeId}`);
    await page.locator('.ingredients__item', { hasText: 'Crème fraîche' }).locator('.ingredients__why').click();
    await afterPost(page, () => page.locator('.why-sheet:popover-open').getByTestId('split-unpick').click());
    await expect(line).toHaveCount(0);
  } finally {
    await formPost(page)('/recipes/choose-split', { recipeId, original: 'crème fraîche', split: 'false' });
    await formPost(page)('/shopping/remove-recipe', { recipeId });
    await deletePerson(page, robinId);
    await deletePerson(page, alexId);
  }
  expect(errors).toEqual([]);
});

// The same for somebody who only dislikes the crème fraîche: chosen under "Geschmack", said while cooking.
test('Recipe: take a portion out for a dislike, the cooking mode says when', async ({ page }, info) => {
  test.skip(info.project.name !== 'handy-fresh', 'fresh household, phone run only');
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });

  const suffix = Date.now() % 100000;
  const lena = `Mag nicht ${suffix}`;
  const alex = `Alles ${suffix}`;
  const { personId: lenaId } = await ownPerson(page, lena, { dislikes: 'Crème fraîche' });
  const { personId: alexId } = await ownPerson(page, alex);
  const recipeId = 'yellow-pasta-cremefraiche';
  await formPost(page)('/recipes/choose-split', { recipeId, original: 'crème fraîche', taste: 'true', person: lenaId, split: 'false' });
  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${lenaId},${alexId}`), url: page.url() }]);
    await page.goto(`/recipe/${recipeId}/cook`);
    await expect(page.locator('[data-cook-portion]')).toHaveCount(0);

    await page.goto(`/recipe/${recipeId}`);
    const offer = page.locator('[data-taste-split]');
    await expect(offer).toContainText(`Die Portion für ${lena} abnehmen, bevor Crème fraîche dazukommt.`);
    await afterPost(page, () => offer.getByTestId('split-pick').click());
    await expect(offer).toContainText('Für dieses Rezept gewählt.');
    await expectNoHorizontalScroll(page);

    await page.goto(`/recipe/${recipeId}/cook`);
    await expect(page.locator('.cook-step', { hasText: 'Schritt 4' }).locator('[data-cook-portion]')).toContainText(`Die Portion für ${lena} abnehmen`);

    // A taste changes no line, so the text as written says it too, and the choice stays on that page.
    await page.goto(`/recipe/${recipeId}/cook?version=original`);
    await expect(page.locator('[data-cook-portion]')).toHaveCount(1);

    await page.goto(`/recipe/${recipeId}`);
    await afterPost(page, () => offer.getByTestId('split-unpick').click());
    await expect(offer.getByTestId('split-pick')).toBeVisible();
  } finally {
    await formPost(page)('/recipes/choose-split', { recipeId, original: 'crème fraîche', taste: 'true', person: lenaId, split: 'false' });
    await deletePerson(page, lenaId);
    await deletePerson(page, alexId);
  }
  expect(errors).toEqual([]);
});
