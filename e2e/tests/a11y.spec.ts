import AxeBuilder from '@axe-core/playwright';
import { test, expect } from './fixtures';

// Accessibility gate (backlog `a11y-ci`, follows the a11y pass in #88): axe-core checks the
// main pages in light and dark on the phone and fails on serious or critical violations,
// so contrast, labels and roles stay true as the UI grows. Moderate and minor findings are
// left to the reviewer. On the markets page only the map canvas is left out: its tiles and
// controls come from OpenStreetMap and Leaflet; the lists below it are checked.
const pages = [
  '/', '/einkauf', '/woche', '/profile', '/import', '/hilfe', '/datenschutz', '/entwicklung',
  // More pages (backlog `a11y-ci-more-pages`, idea from #120).
  '/einkauf/maerkte', '/tagebuch', '/tagebuch/bericht', '/neuigkeiten', '/profile/sprache',
  '/profile/person/standard', '/recipe/green-haehnchen-reis/kochen', '/anleitung/teilen', '/anleitung/timer',
];
const schemes = ['light', 'dark'] as const;

test.skip(({ isMobile }) => !isMobile, 'Phone only: the layout that most people use; desktop adds CI time, not new rules.');

async function seriousViolations(page: import('@playwright/test').Page): Promise<string[]> {
  const result = await new AxeBuilder({ page }).exclude('.market-map__canvas').withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa']).analyze();
  return result.violations
    .filter(v => v.impact === 'serious' || v.impact === 'critical')
    .map(v => `${v.id} (${v.impact}): ${v.nodes.slice(0, 3).map(n => n.target.join(' ')).join(' | ')}`);
}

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
    await page.goto('/woche?ab=2026-01-05');
    await expect(page.locator('.plan-day--past').first()).toBeVisible();
    await page.waitForLoadState('networkidle');
    expect(await seriousViolations(page)).toEqual([]);
  });

  // The restore block on the privacy page is collapsed by default; open it so its form
  // and the danger button are checked too (#136: the button failed contrast unseen).
  test(`No serious a11y violation on the opened restore form (${scheme})`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    await page.goto('/datenschutz');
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
