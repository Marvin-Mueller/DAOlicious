import { ownPerson } from './diary-person';
import { afterPost, test, expect } from './fixtures';
import { blankMapTiles } from './map-tiles';
import { closeSheets, openSheet, popoverIds } from './open-sheet';

// No sheet is taller than the screen: its top stays in view and what does not fit scrolls
// inside it, on the smallest phones and with the largest text (base/09-audience-sheets.css).

const screens = [
  { name: '375 × 667', width: 375, height: 667, text: '' },
  { name: '320 × 568', width: 320, height: 568, text: '' },
  { name: '375 × 667, "Sehr gross"', width: 375, height: 667, text: 'sehr-gross' },
];
const pages = ['/', '/recipes', '/recipe/yellow-kartoffelgratin', '/shopping', '/shopping/markets', '/shopping/pantry', '/week',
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

    test('"Warum?" for several people keeps every verdict in its box', async ({ page }) => {
      const { personId, post } = await ownPerson(page, `Warum ${screen.width} ${screen.text}`);
      try {
        await page.goto('/recipe/yellow-kartoffelgratin');
        await openSheet(page, 'why-sheet');
        const sheet = page.locator('#why-sheet');
        await expect(sheet.locator('.fact-label__value--verdict').first()).toBeVisible();
        expect(await sheet.evaluate(el => {
          const box = el.querySelector('.fact-label')!.getBoundingClientRect();
          return [...el.querySelectorAll('.fact-label__value')].filter(v => v.getBoundingClientRect().right > box.right).map(v => v.textContent!.trim());
        })).toEqual([]);
      } finally {
        await post('/profile/delete', { id: personId });
      }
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

    test('"Beschwerden eintragen" opens at its top again after "Eintragen" and after a tap beside it', async ({ page }, testInfo) => {
      const { personId, post } = await ownPerson(page, `Blatt ${testInfo.testId.slice(-6)}`);
      try {
        await page.goto(`/diary?person=${personId}`);
        const sheet = page.locator('#diary-complaint');
        const open = () => page.locator('[popovertarget="diary-complaint"]').first().click();
        const toEnd = () => sheet.evaluate(el => { el.scrollTop = el.scrollHeight; return el.scrollTop; });
        const showsTop = async () => {
          await expect(sheet.locator('.sheet__title')).toBeInViewport({ ratio: 1 });
          await expect(sheet.getByRole('button', { name: 'Abbrechen' })).toBeInViewport({ ratio: 1 });
          expect(await sheet.evaluate(el => el.scrollTop)).toBe(0);
        };

        await open();
        expect(await toEnd()).toBeGreaterThan(0);
        await page.mouse.click(5, 5); // beside the sheet
        await expect(sheet).toBeHidden();
        await open();
        await showsTop();

        await sheet.locator('label.chip', { hasText: 'Blähungen' }).click();
        await afterPost(page, () => sheet.getByRole('button', { name: 'Eintragen' }).click());
        await expect(sheet).toBeHidden();
        await open();
        await showsTop();
      } finally { await post('/profile/delete', { id: personId }); }
    });

    test('A tap inside a scrolled sheet leaves it where it is', async ({ page }) => {
      await page.goto('/recipes');
      await page.locator('.audience__pill').first().click();
      const sheet = page.locator('#audience-label-guest');
      const more = sheet.locator('.stepper__btn').last();
      await more.scrollIntoViewIfNeeded();
      const before = await sheet.evaluate(el => el.scrollTop);
      await afterPost(page, () => more.click());
      await expect(sheet).toBeVisible();
      expect(await sheet.evaluate(el => el.scrollTop)).toBe(before);
    });

    // A choice in a settings sheet is a link back to "?sheet=…": the sheet closes and opens again.
    for (const { id, choice } of [{ id: 'darstellung', choice: '.text-size-picker a' }, { id: 'sprache', choice: '.settings-sheet__body a' }]) {
      test(`A choice at the end of the sheet "${id}" stays on the screen`, async ({ page }) => {
        await page.goto('/profile');
        await page.locator(`.settings-row[popovertarget="${id}"]`).click();
        const sheet = page.locator(`#${id}`);
        await expect(sheet).toBeVisible();
        const pageAt = await page.evaluate(() => scrollY); // the row may sit below the first screen
        const before = await sheet.evaluate(el => { el.scrollTop = el.scrollHeight; return el.scrollTop; });
        // "Darstellung" is taller than all three screens, the list of languages not everywhere.
        if (id === 'darstellung') expect(before).toBeGreaterThan(0);
        const last = sheet.locator(choice).last();
        await afterPost(page, () => last.click());
        await expect(page).toHaveURL(new RegExp(`sheet=${id}`));
        await expect(sheet).toBeVisible();
        await expect(last).toHaveAttribute('aria-current', /page|true/);
        await expect(last).toBeInViewport({ ratio: 0.95 }); // scrolled to the edge, give or take half a pixel
        expect(await page.evaluate(() => scrollY)).toBe(pageAt); // only the sheet scrolls, not the page behind it
      });
    }

    test.describe('While the sheet follows a job', () => {
      test.use({ serviceWorkers: 'block' }); // the page's own request is edited below

      test('Every refresh leaves the scrolled sheet where it is', async ({ page }) => {
        // The refreshing line of a plate photo being read, without the photo.
        await page.route(url => url.pathname === '/diary', async route => {
          const response = await route.fetch();
          const html = await response.text();
          await route.fulfill({ response, body: html.replace('<form id="diary-meal-form"', '<div data-autorefresh="1000"></div>$&') });
        });
        await page.setViewportSize({ width: screen.width, height: 320 }); // so that this short sheet scrolls
        await page.goto('/diary?person=standard&plate-problem=empty');
        const sheet = page.locator('#diary-meal');
        await expect(sheet).toBeVisible();
        let before = 0;
        await afterPost(page, async () => {
          before = await sheet.evaluate(el => { el.scrollTop = el.scrollHeight; return el.scrollTop; });
        });
        expect(before).toBeGreaterThan(0);
        await expect(sheet).toBeVisible();
        expect(await sheet.evaluate(el => el.scrollTop)).toBe(before);
      });
    });

    test('A long button leaves the title of its sheet enough room', async ({ page }) => {
      await page.goto('/diary?person=standard');
      await openSheet(page, 'diary-complaint');
      const sheet = page.locator('#diary-complaint');
      const title = sheet.locator('.sheet__title');
      await title.evaluate(el => { el.textContent = 'Was ist aufgebraucht?'; });
      const button = sheet.locator('.sheet__head > .btn');
      await button.evaluate(el => { el.textContent = 'Nichts ändern'; });
      await expect(button).toBeInViewport({ ratio: 1 });
      const lines = await title.evaluate(el => el.getBoundingClientRect().height / parseFloat(getComputedStyle(el).lineHeight));
      expect(Math.round(lines)).toBeLessThanOrEqual(2);
      expect(await sheet.evaluate(el => el.scrollWidth - el.clientWidth)).toBeLessThanOrEqual(1);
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
