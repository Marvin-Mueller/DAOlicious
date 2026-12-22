import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Original · Angepasst" on a Yellow recipe (ADR 0034): the adapted view is the
// default, the substitute stands in the ingredient line and next to the original in the
// steps; "Original" shows the recipe as written and keeps the switch in view. The page carries
// both texts, so switching happens on the device: no request, the page stays where it is.

const recipe = '/recipe/yellow-kartoffelgratin';

/** The switch is fully visible below the floating back/save buttons (toBeInViewport also passes when covered). */
async function expectBelowTopBar(page: import('@playwright/test').Page, toggle: import('@playwright/test').Locator) {
  await expect(async () => {
    const bar = await page.locator('.recipe__bar').boundingBox();
    const box = await toggle.boundingBox();
    expect(box).not.toBeNull();
    expect(box!.y).toBeGreaterThanOrEqual((bar ? bar.y + bar.height : 0) - 1);
  }).toPass();
}

test('The switch toggles between the adapted and the original recipe', async ({ page, hasTouch }) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const errors: string[] = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });

  await page.goto(recipe);
  const toggle = page.getByRole('navigation', { name: 'Fassung' });
  const original = toggle.getByRole('link', { name: 'Original' });
  const adapted = toggle.getByRole('link', { name: 'Angepasst' });
  await expect(adapted).toHaveAttribute('aria-current', 'page');
  // Yellow shows only its label on the page; what changed sits in the "Warum?" sheet.
  await expect(page.locator('.adapt__summary')).toHaveCount(0);
  const marks = page.locator('.ingredients mark.adapted');
  // Swiss German shows the cream as "Rahm" (ADR 0008): either name is right.
  await expect(marks).toHaveText([/Laktosefreie Sahne|Laktosefreier Rahm/]);
  await expect(page.locator('.ingredients .adapted__was')).toHaveText(/^(Sahne|Rahm)$/);
  // Read in order: what was replaced, then the substitute.
  await expect(page.locator('.ingredients__item--adapted .amount-line__name').first()).toHaveText(/^Ersetzt: (Sahne|Rahm) (Laktosefreie Sahne|Laktosefreier Rahm)$/);
  await expect(page.locator('.steps mark.adapted').first()).toContainText(/Laktosefreie Sahne|Laktosefreier Rahm/);
  await expectNoHorizontalScroll(page);

  // What changed is in the "Warum?" sheet (left-out lines: RecipePrintTests; the demo excerpt in
  // CI leaves nothing out here, the full SIGHI list does).
  const changes = page.locator('[data-version-part="why-changes"]').getByTestId('adapt-changes');
  await expect(changes).toBeHidden();
  await tap(page.locator('.verdict-panel__why'));
  await expect(changes).toBeVisible();
  await expect(changes).toContainText('1 Zutat ersetzt');
  await expect(changes).toContainText(/(Laktosefreie Sahne|Laktosefreier Rahm) statt (Sahne|Rahm)/);
  await expect(changes).toContainText('Angepasst: Schritt');
  await page.keyboard.press('Escape');
  await expect(changes).toBeHidden();

  const requests: string[] = [];
  page.on('request', (r) => { if (['document', 'fetch'].includes(r.resourceType())) requests.push(r.url()); });
  await tap(original);
  await expect(page).toHaveURL(/version=original/);
  await expect(original).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('mark.adapted')).toHaveCount(0);
  await expect(page.locator('.adapt__summary')).toHaveCount(0);
  await expect(toggle).toBeInViewport();
  await expectBelowTopBar(page, toggle);

  await tap(adapted);
  await expect(page).not.toHaveURL(/version=/);
  await expect(marks).toHaveCount(1);
  await expectBelowTopBar(page, toggle);
  expect(requests).toEqual([]);
  expect(errors).toEqual([]);
});

test('Green and Red recipes have no switch', async ({ page }) => {
  await page.goto('/recipe/green-haehnchen-reis');
  await expect(page.locator('[data-tour="recipe-adapt"]')).toHaveCount(0);
  await page.goto('/recipe/red-shakshuka');
  await expect(page.locator('[data-tour="recipe-adapt"]')).toHaveCount(0);
});

test('Cooking mode follows the chosen version', async ({ page, hasTouch }) => {
  // The dock's "Kochen" carries the switch, so cooking shows the same text.
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const errors: string[] = [];
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
  const cook = page.locator('.section-dock__cook');

  await page.goto(recipe);
  await tap(cook);
  await expect(page).toHaveURL(/\/cook$/);
  const prepare = page.locator('#schritt-0');
  await expect(prepare.locator('mark.adapted')).toHaveText([/Laktosefreie Sahne|Laktosefreier Rahm/]);
  await expect(prepare).toContainText(/statt (Sahne|Rahm)/);
  await expect(page.locator('.cook-step__text mark.adapted--step').first()).toContainText(/Laktosefreie Sahne|Laktosefreier Rahm/);
  await expectNoHorizontalScroll(page);

  // Closing leads back to the same version; "Original" there opens cooking as written.
  await tap(page.getByRole('link', { name: 'Kochmodus beenden' }));
  await expect(page).not.toHaveURL(/version=/);
  await tap(page.getByRole('navigation', { name: 'Fassung' }).getByRole('link', { name: 'Original' }));
  await expect(page).toHaveURL(/version=original/);
  await tap(cook);
  await expect(page).toHaveURL(/\/cook\?version=original$/);
  await expect(page.locator('mark.adapted')).toHaveCount(0);
  await expect(page.locator('#schritt-0')).toContainText(/(Sahne|Rahm)/);
  expect(errors).toEqual([]);
});
