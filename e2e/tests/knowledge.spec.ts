import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Knowledge articles (ADR 0041, wish 23b): "Mehr dazu" under the reasons opens the article
// behind them, the article shows its sources, "Zurück" returns to the recipe; "So bewerten
// wir" opens the rating article; the help lists every article.
test('Recipe: "Mehr dazu" opens the article and comes back', async ({ page }) => {
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  const more = page.locator('.verdict-panel__more');
  await expect(more).toBeVisible();
  await expect(more.locator('a')).not.toHaveCount(0);

  await more.locator('a', { hasText: 'Histamin im Essen' }).click();
  await expect(page).toHaveURL(/\/wissen\/histamine-in-food\?returnUrl=/);
  await expect(page.locator('h1')).toHaveText('Warum gereifte und fermentierte Lebensmittel?');
  await expect(page.locator('.article__sources li')).not.toHaveCount(0);
  await expect(page.locator('.article__disclaimer')).toContainText('Kein medizinisches Versprechen');
  await expectNoHorizontalScroll(page);

  await page.locator('a.back-link').click();
  await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche$/);
  await expect(page.locator('.verdict-panel')).toBeVisible();
});

test('Recipe: "So bewerten wir" opens the rating article', async ({ page }) => {
  await page.goto('/recipe/yellow-pasta-cremefraiche');
  await page.locator('.verdict-panel__info').click();
  await expect(page).toHaveURL(/\/wissen\/rating\?/);
  await expect(page.locator('h1')).toHaveText('So bewerten wir');
});

test('Help: "Hintergründe" lists the articles', async ({ page }) => {
  await page.goto('/hilfe');
  // The background articles come first; the kitchen how-tos follow as their own group.
  const rows = page.locator('#wissen > ul.list').first().locator('a.row');
  await expect(rows).toHaveCount(12);
  await expect(rows.filter({ hasText: 'Nickel im Essen' })).toHaveCount(1);
  await expect(page.locator('#techniken + ul.list a.row')).toHaveCount(3);
  await rows.filter({ hasText: 'Was ist DAO?' }).click();
  await expect(page.locator('h1')).toHaveText('Was ist DAO?');
  await page.locator('a.back-link').click();
  await expect(page).toHaveURL(/\/hilfe#wissen$/);
});
