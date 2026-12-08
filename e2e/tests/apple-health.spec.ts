import { test, expect, expectNoHorizontalScroll } from './fixtures';

// "Add to Apple Health" (wish 12h): on an iPhone the diary shows a send button next to a logged
// meal's energy that opens the "DAOlicious Health" Shortcut with the serving as JSON, and a
// set-up hint that leads to the help answer. Elsewhere both stay hidden.
const iPhone = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1';

async function personWithMeal(page: import('@playwright/test').Page, name: string) {
  await page.goto('/tagebuch');
  const form = async (url: string, fields: Record<string, string>) => page.request.post(url, {
    form: { __RequestVerificationToken: await page.locator('input[name="__RequestVerificationToken"]').first().inputValue(), ...fields },
    maxRedirects: 0,
  });
  await form('/profile/speichern', { id: '', name });
  await page.goto('/tagebuch');
  const link = page.locator('.diary__people a', { hasText: name });
  const personId = new URL(await link.getAttribute('href') ?? '', 'http://x').searchParams.get('person')!;
  // Nothing to hand over yet: no set-up hint either.
  await page.goto(`/tagebuch?person=${personId}`);
  await expect(page.locator('.diary__health')).toHaveCount(0);
  await form('/tagebuch/mahlzeit', { personId, recipeId: 'yellow-kartoffelgratin' });
  return { personId, form };
}

test.describe('on an iPhone', () => {
  test.use({ userAgent: iPhone });

  test('Diary: a meal with values hands itself to the Health shortcut', async ({ page }, testInfo) => {
    test.skip(testInfo.project.name !== 'handy', 'creates a person in the shared demo household');
    const { personId, form } = await personWithMeal(page, 'Health Test');
    try {
      await page.goto(`/tagebuch?person=${personId}`);
      const send = page.getByRole('link', { name: /^Zu Apple Health hinzufügen: / });
      await expect(send).toBeVisible();
      const href = await send.getAttribute('href') ?? '';
      expect(href).toMatch(/^shortcuts:\/\/run-shortcut\?name=DAOlicious%20Health&input=text&text=/);
      const meal = JSON.parse(new URL(href.replace('shortcuts://', 'https://x/')).searchParams.get('text')!);
      expect(meal.energy_kcal).toBeGreaterThan(0);
      expect(Object.keys(meal)).toEqual(expect.arrayContaining(['date', 'protein_g', 'sodium_mg']));
      await expectNoHorizontalScroll(page);

      // The set-up hint opens the help answer with the steps.
      await page.getByRole('link', { name: 'So richtest du es ein' }).click();
      await expect(page).toHaveURL(/\/hilfe#health$/);
      await expect(page.locator('#health')).toHaveAttribute('open', '');
      await expect(page.locator('#health ol li')).toHaveCount(4);
      await expect(page.locator('#health')).toContainText('DAOlicious Health');
    } finally {
      await form('/profile/loeschen', { id: personId });
    }
  });
});

test('Diary: no Health button where there is no Apple Health', async ({ page }) => {
  await page.goto('/tagebuch');
  await expect(page.locator('h1')).toHaveText('Tagebuch');
  await expect(page.locator('[data-apple-health]:visible')).toHaveCount(0);
});
