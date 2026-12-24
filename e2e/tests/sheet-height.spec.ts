import { test, expect } from './fixtures';
import { blankMapTiles } from './map-tiles';
import { closeSheets, openSheet, popoverIds } from './open-sheet';

// No sheet is taller than the screen: its top stays in view and what does not fit scrolls
// inside it, on the smallest phones and with the largest text (base/09-audience-sheets.css).

const screens = [
  { name: '375 × 667', width: 375, height: 667, text: '' },
  { name: '320 × 568', width: 320, height: 568, text: '' },
  { name: '375 × 667, "Sehr gross"', width: 375, height: 667, text: 'sehr-gross' },
];
const pages = ['/', '/recipe/yellow-kartoffelgratin', '/shopping', '/shopping/markets', '/shopping/pantry', '/week',
  '/diary?person=standard', '/eating-out', '/profile', '/profile/person/standard', '/design'];

test.use({ contextOptions: { reducedMotion: 'reduce' } });

for (const screen of screens) {
  test.describe(screen.name, () => {
    test.use({ viewport: { width: screen.width, height: screen.height } });
    test.beforeEach(async ({ context, baseURL }) => {
      if (screen.text) await context.addCookies([{ name: 'dao-text', value: screen.text, url: baseURL! }]);
    });

    test('Every sheet fits the screen and scrolls to its end', async ({ page }) => {
      test.slow();
      const wrong: string[] = [];
      let seen = 0;
      await blankMapTiles(page);
      for (const path of pages) {
        await page.goto(path);
        for (const id of await popoverIds(page, '.sheet[popover]')) {
          await openSheet(page, id);
          seen++;
          const problems = await page.locator(`#${id}`).evaluate(sheet => {
            const box = sheet.getBoundingClientRect();
            const found: string[] = [];
            if (box.top < 0) found.push(`starts ${Math.round(-box.top)} px above the screen`);
            if (box.bottom > innerHeight + 1) found.push('ends below the screen');
            if (sheet.scrollWidth > sheet.clientWidth + 1) found.push(`scrolls sideways by ${sheet.scrollWidth - sheet.clientWidth} px`);
            sheet.scrollTop = sheet.scrollHeight;
            const buttons = [...sheet.querySelectorAll<HTMLElement>('button, a[href], input')].filter(b => b.checkVisibility() && b.closest('[popover]') === sheet);
            const last = buttons.at(-1)?.getBoundingClientRect();
            if (last && last.bottom > box.bottom + 1) found.push('its last control cannot be reached');
            return found;
          });
          wrong.push(...problems.map(p => `${path} #${id} ${p}`));
          await closeSheets(page);
        }
      }
      expect(seen).toBeGreaterThan(20);
      expect(wrong).toEqual([]);
    });

    test('"Beschwerden eintragen": title and "Abbrechen" are on the screen, "Speichern" one scroll away', async ({ page }) => {
      await page.goto('/diary?person=standard');
      await page.locator('[popovertarget="diary-complaint"]').first().click();
      const sheet = page.locator('#diary-complaint');
      await expect(sheet.locator('.sheet__title')).toBeInViewport({ ratio: 1 });
      await expect(sheet.getByRole('button', { name: 'Abbrechen' })).toBeInViewport({ ratio: 1 });
      const box = (await sheet.boundingBox())!;
      await page.mouse.move(box.x + box.width / 2, box.y + box.height / 2);
      await page.mouse.wheel(0, 2_000);
      await expect(sheet.locator('button[type="submit"]').last()).toBeInViewport({ ratio: 1 });
    });

    test('A name longer than the line breaks and leaves "Abbrechen" in the sheet', async ({ page }) => {
      await page.goto('/diary?person=standard');
      await openSheet(page, 'diary-complaint');
      const sheet = page.locator('#diary-complaint');
      await sheet.locator('.sheet__title').evaluate(title => { title.textContent = 'Süsskartoffelstampf'; });
      await expect(sheet.getByRole('button', { name: 'Abbrechen' })).toBeInViewport({ ratio: 1 });
      expect(await sheet.evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
    });
  });
}
