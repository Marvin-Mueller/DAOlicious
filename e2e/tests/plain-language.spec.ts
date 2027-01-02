import AxeBuilder from '@axe-core/playwright';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Plain language (docs/features/display-settings.md point 4): a device setting under
// Settings → Darstellung; the verdict meaning, the "why" lines and the disclaimer get short
// sentences, the verdict itself stays the same.
test('"Einfach" switches the rating texts to plain language and back', async ({ page }) => {
  await page.goto('/profile');
  // In the "Darstellung" sheet; a choice comes back with the sheet open.
  await page.getByTestId('look-row').click();
  const texts = page.getByRole('navigation', { name: 'Texte' });
  const simple = texts.getByRole('link', { name: 'Einfach' });
  const normal = texts.getByRole('link', { name: 'Normal' });
  await expect(normal).toHaveAttribute('aria-current', 'page');

  await simple.click();
  await expect(page).toHaveURL(/\/profile\?sheet=darstellung$/);
  await expect(page.locator('#darstellung')).toBeVisible();
  await expect(simple).toHaveAttribute('aria-current', 'page');
  await expect(page.locator('#bewertung-blatt')).toContainText('Wir prüfen jede Zutat. Dabei schauen wir');
  await expect(page.locator('#bewertung-blatt')).toContainText('Das ist kein medizinisches Versprechen.');
  await expectNoHorizontalScroll(page);

  // The recipe page explains the same verdict and its reasons in plain words.
  await page.goto('/recipe/green-haehnchen-reis');
  await expect(page.getByText('Laut Liste verträglich. Du kochst es so, wie es ist.').first()).toBeVisible();
  await page.goto('/recipe/red-shakshuka');
  await expect(page.getByText('Hat Histamin drin und lässt den Körper Histamin freisetzen.').first()).toBeAttached(); // in the why sheet
  await expect(page.getByText('Das Gericht braucht diese Zutat. Es gibt keinen Ersatz.').first()).toBeAttached(); // in the why sheet

  // Back to normal: the original wording returns.
  await page.goto('/profile');
  await page.getByTestId('look-row').click();
  await page.getByRole('navigation', { name: 'Texte' }).getByRole('link', { name: 'Normal' }).click();
  await expect(page.locator('#bewertung-blatt')).toContainText('Wir prüfen jede Zutat auf Histamin');
  await page.goto('/recipe/red-shakshuka');
  await expect(page.getByText('Enthält Histamin und setzt Histamin frei.').first()).toBeAttached(); // in the why sheet
});

// The note comes from the knowledge base, not from the app's texts, and has its own plain version.
test("A substitute's note speaks plainly too", async ({ page, context, baseURL }) => {
  await context.addCookies([{ name: 'dao-plain', value: 'an', url: baseURL! }]);
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  await page.getByRole('button', { name: 'Warum Crème fraîche?' }).first().click();
  await expect(page.locator('.why-sheet .why__note').filter({ visible: true }).first())
    .toHaveText('Macht Saucen schön dick. Schmeckt leicht nach Kokos. Auch ohne Histamin.');
  const opener = page.locator('.why-sheet .why .swap-link').filter({ visible: true }).first();
  await opener.click();
  const sheet = page.locator(`#${await opener.getAttribute('popovertarget')}`);
  await expect(sheet.locator('.facts')).toContainText('Macht Saucen schön dick. Schmeckt leicht nach Kokos.');
  await expectNoHorizontalScroll(page);
});

// The a11y gate once more with plain language on (plan point 5): the plain texts sit in the
// same elements, so only the pages that show them are checked, not the whole list again.
for (const path of ['/profile', '/', '/recipe/red-shakshuka']) {
  test(`No serious a11y violation on ${path} with plain language`, async ({ page, context, baseURL }) => {
    await context.addCookies([{ name: 'dao-plain', value: 'an', url: baseURL! }]);
    await page.goto(path);
    await page.waitForLoadState('networkidle');
    const result = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
    expect(result.violations.filter(v => v.impact === 'serious' || v.impact === 'critical').map(v => v.id)).toEqual([]);
  });
}
