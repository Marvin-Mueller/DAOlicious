import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// Monthly review (wish 32b, docs/features/monthly-review.md): "Monatsrückblick" opens the person's month as a card
// above the timeline, with plain counts and a share sheet. A person of its own, so the demo
// diary stays as it was.

test('Diary: the monthly review counts the month and opens its share sheet', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const errors: string[] = [];
  page.on('pageerror', e => errors.push(e.message));
  const { personId, post } = await ownPerson(page, `Monat ${testInfo.project.name}`);
  try {
    await post('/tagebuch/mahlzeit', { personId, recipeId: 'green-haehnchen-reis' });
    await post('/tagebuch/beschwerden', { personId, complaint: 'Headache', strength: '2' });
    await page.goto(`/tagebuch?person=${personId}`);

    await tap(page.getByRole('button', { name: 'Mehr' }));
    await tap(page.getByRole('link', { name: 'Monatsrückblick' }));
    const card = page.locator('#diary-month');
    await expect(card).toBeVisible();
    await expect(card.getByRole('heading', { level: 2 })).toHaveText(/\S/);
    await expect(card).toContainText('1 Mahlzeit, davon 1 aus der Sammlung');
    await expect(card).toContainText('1\u2011mal Beschwerden');
    // Nothing earlier is stored and the month is the current one: no arrows to tap.
    await expect(card.locator('.month-card__nav a')).toHaveCount(0);
    await expectNoHorizontalScroll(page);

    await tap(card.getByRole('button', { name: 'Teilen' }));
    const sheet = page.locator('#month-share');
    await expect(sheet).toBeVisible();
    await expect(sheet).toContainText('Beschwerden und „Nicht vertragen“ bleiben auf dem Handy');
    await expect(sheet.getByRole('button', { name: 'Als Bild teilen' })).toBeVisible();
    // The image's source never carries complaints.
    await expect(page.locator('#month-card-image')).not.toContainText('Beschwerden');
    await tap(sheet.getByRole('button', { name: 'Fertig' }));
    await expect(sheet).toBeHidden();
    expect(errors).toEqual([]);
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});
