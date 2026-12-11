import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { deletePerson, ownPerson } from './diary-person';

// "One pot, two portions" (docs/plans/split-portion.md, ADR 0076): with someone at the table who
// eats everything, the crème fraîche of the demo pasta concerns only the person who avoids lactose, and it
// goes in at step 4, so the "why?" sheet offers to take that portion out before, with the substitute
// that works for that person only (lactose-free; the others keep the original). Fresh household;
// both added people are deleted at the end, because other fresh specs count the people.
test('Recipe: the why sheet offers to take one portion out before a late line', async ({ page }, info) => {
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

    // Tap the ingredient's name in the traffic light's sentence, as a person would.
    await page.locator('.verdict-panel__details > summary').click(); // the verdict box opens on its label
    await page.locator('.verdict-panel button[popovertarget^="why-"]', { hasText: /Crème fraîche/ }).first().click();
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
