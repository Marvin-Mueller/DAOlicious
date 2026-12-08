import { readFile } from 'node:fs/promises';
import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// Nutrition CSV export (wish 12g): below the nutrition summary of the doctor report, "Pro
// Mahlzeit" and "Pro Tag" download the period's values. A person of its own, so the demo
// diary stays as it was.

test('Report: the CSV buttons download the nutrients per meal and per day', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const { personId, post } = await ownPerson(page, `Export ${testInfo.project.name}`);
  try {
    await post('/tagebuch/mahlzeit', { personId, recipeId: 'green-haehnchen-reis' });
    await page.goto(`/tagebuch/bericht?person=${personId}&wochen=2`);
    const group = page.getByRole('group', { name: 'Als Tabelle (CSV) für andere Apps' });
    await expect(group).toBeVisible();
    await expectNoHorizontalScroll(page);

    const read = async (name: string) => {
      const button = group.getByRole('link', { name });
      await button.scrollIntoViewIfNeeded();
      const [download] = await Promise.all([page.waitForEvent('download'), tap(button)]);
      return { file: download.suggestedFilename(), text: (await readFile(await download.path())).toString('utf8').replace(/^﻿/, '') };
    };

    const meals = await read('Pro Mahlzeit');
    expect(meals.file).toMatch(/^naehrwerte-mahlzeiten-\d{4}-\d{2}-\d{2}-\d{4}-\d{2}-\d{2}\.csv$/);
    const mealLines = meals.text.trim().split('\r\n');
    expect(mealLines[0]).toMatch(/^Tag,Uhrzeit,Mahlzeit,Energie \(kcal\),/);
    expect(mealLines).toHaveLength(2);
    expect(mealLines[1]).toMatch(/,\d+(\.\d)?,/);

    const days = await read('Pro Tag');
    expect(days.file).toMatch(/^naehrwerte-tage-/);
    expect(days.text.trim().split('\r\n')[1]).toMatch(/^\d{4}-\d{2}-\d{2},1,1,\d+/);
    // The page itself stays where it was.
    await expect(page).toHaveURL(/\/tagebuch\/bericht/);
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});
