import { test, expect } from './fixtures';
import { schemes, seriousViolations } from './axe';

// Accessibility gate (backlog `a11y-ci`, follows the a11y pass in #88): axe-core checks the
// pages in light and dark on the phone and fails on serious or critical violations (rules in
// ./axe.ts), so contrast, labels and roles stay true as the UI grows. Pages that need a link
// made on the way are checked where it is made: the guest form in plan-guests.spec.ts, a
// valid invitation in accounts.spec.ts.
const pages = [
  '/', '/shopping', '/week', '/profile', '/import', '/help', '/privacy', '/roadmap',
  // More pages (backlog `a11y-ci-more-pages`, idea from #120).
  '/shopping/markets', '/shopping/receipt', '/diary', '/diary/report', '/news', '/profile/language', '/profile/reminders',
  '/profile/person/standard', '/recipe/green-haehnchen-reis/cook', '/guide/share', '/guide/timer',
  '/eating-out', '/eating-out?language=fr', '/eating-out/menu', '/eating-out/restaurants', '/knowledge/dao', '/knowledge/course/histamine-basics',
  // The rest (backlog `a11y-ci-remaining-pages`): forms opened without saving, the menu draft
  // only read by menu-photo.spec.ts (014c is changed there), links in their "no longer valid"
  // state, the sign-in, offline and not-found pages.
  '/profile/group/new', '/profile/groups', '/profile/households', '/recipe/yellow-kartoffelstock/edit', '/shopping/pantry',
  '/eating-out/menu/draft/0000000000000000000000000000014d',
  '/guest/kein-gueltiger-link', '/invite/kein-gueltiger-link', '/sign-in', '/offline', '/not-found',
];

// Every test only looks at its own page, so the CI parts can share this long file.
test.describe.configure({ mode: 'parallel' });
test.skip(({ isMobile }) => !isMobile, 'Phone only: the layout that most people use; desktop adds CI time, not new rules.');

// The market map loads its tiles from OpenStreetMap, which CI cannot rely on: answer every
// tile request with a blank tile, so the page renders the same everywhere.
const blankTile = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=', 'base64');
async function blankMapTiles(page: import('@playwright/test').Page): Promise<void> {
  await page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 200, contentType: 'image/png', body: blankTile }));
}

for (const scheme of schemes) {
  for (const path of pages) {
    test(`No serious a11y violation on ${path} (${scheme})`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
      await blankMapTiles(page);
      await page.goto(path);
      await page.waitForLoadState('networkidle');
      expect(await seriousViolations(page)).toEqual([]);
    });
  }

  // A week in the past renders every day as "past", so the gate does not depend on the
  // weekday the CI runs on (past days broke contrast only from Tuesday on).
  test(`No serious a11y violation on a past week (${scheme})`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/week?from=2026-01-05');
    await expect(page.locator('.plan-day--past').first()).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(await seriousViolations(page)).toEqual([]);
  });

  // A recipe typed by hand opens an empty draft to check; left untouched, it is not listed as
  // an open draft on the import page, so the shared household stays as it was.
  test(`No serious a11y violation on a new recipe draft (${scheme})`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/import');
    await page.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type="submit"]').click();
    await expect(page).toHaveURL(/\/import\/draft\//);
    await expect(page.locator('input[name="Form.Title"]')).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(await seriousViolations(page)).toEqual([]);
  });

  // The restore block on the privacy page is collapsed by default; open it so its form
  // and the danger button are checked too (#136: the button failed contrast unseen).
  test(`No serious a11y violation on the opened restore form (${scheme})`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/privacy');
    await page.locator('.privacy__restore > summary').click();
    await expect(page.locator('#restore-file')).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(await seriousViolations(page)).toEqual([]);
  });

  test(`No serious a11y violation on a recipe page (${scheme})`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/');
    await page.locator('a[href^="/recipe/"]').first().click();
    await expect(page.locator('.verdict-panel')).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(await seriousViolations(page)).toEqual([]);
  });
}

// Sheets (native popovers) are hidden while a page is checked, so axe never saw them (idea
// `a11y-sheets` from #130). Open every sheet of these pages one after the other and check
// only the sheet; new sheets are covered without a test of their own.
const sheetPages = ['/', '/profile', '/recipe/yellow-kartoffelgratin', '/shopping', '/shopping?scan=2000000000015', '/diary?person=standard', '/shopping/markets'];

for (const scheme of schemes) {
  for (const path of sheetPages) {
    test(`No serious a11y violation in the sheets on ${path} (${scheme})`, async ({ page }) => {
      await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
      await blankMapTiles(page);
      await page.goto(path);
      if (path === '/shopping' && await page.locator('#share').count() === 0) {
        // An empty list has no sheets: one own line brings the share and move sheets.
        await page.locator('#shop-add-name').fill(`Kerzen ${Date.now()}`);
        await page.locator('form[action="/shopping/own"] button[type=submit]').click();
        await expect(page.locator('#share')).toHaveCount(1);
      }
      await page.waitForLoadState('networkidle');
      const ids = await page.evaluate(() =>
        [...document.querySelectorAll<HTMLElement>('[popover]')].map(s => s.id).filter(id => id));
      expect(ids.length, `no sheet found on ${path}; drop the page from sheetPages`).toBeGreaterThan(0);

      // Sheets open in the top layer, above the floating bars, but axe's target-size rule does
      // not know the top layer and counts the tabs behind a sheet as covering its buttons.
      await page.evaluate(() => document.querySelectorAll<HTMLElement>('.tabbar, [data-section-dock]')
        .forEach(bar => { bar.style.visibility = 'hidden'; }));

      const found: string[] = [];
      for (const id of ids) {
        // A sheet inside another (a substitute inside its "why" sheet) opens after its parents.
        await page.evaluate(sheetId => {
          const chain: HTMLElement[] = [];
          for (let el = document.getElementById(sheetId); el; el = el.parentElement?.closest<HTMLElement>('[popover]') ?? null) chain.unshift(el);
          // A sheet inside a closed fold (verdict details, "Wie war's?") shows once the fold is open.
          for (let d = chain[0]?.closest('details'); d; d = d.parentElement?.closest('details') ?? null) d.open = true;
          chain.forEach(el => { if (!el.matches(':popover-open')) el.showPopover(); });
        }, id);
        await expect(page.locator(`#${id}`)).toBeVisible();
        found.push(...(await seriousViolations(page, `#${id}`)).map(v => `#${id} ${v}`));
        await page.evaluate(() => document.querySelectorAll<HTMLElement>(':popover-open').forEach(el => el.hidePopover()));
      }

      expect(found).toEqual([]);
    });
  }
}
