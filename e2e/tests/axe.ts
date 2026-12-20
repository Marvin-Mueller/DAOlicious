import AxeBuilder from '@axe-core/playwright';
import { expect, type Page } from '@playwright/test';

// Shared axe-core gate (backlog `a11y-ci`): serious and critical WCAG 2.2 A/AA violations only;
// moderate and minor findings are left to the reviewer. The market map canvas is left out: its
// tiles and controls come from OpenStreetMap and Leaflet.

export const schemes = ['light', 'dark'] as const;

/**
 * Waits for running animations and transitions, after two frames so one a scroll has just
 * set off is counted too. Endless loops and scroll-driven animations (they never finish)
 * are left alone.
 */
export async function settled(page: Page): Promise<void> {
  await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
  await page.evaluate(() => Promise.all(document.getAnimations()
    .filter(a => a.playState === 'running' && a.timeline === document.timeline
      && a.effect?.getComputedTiming().endTime !== Infinity)
    .map(a => a.finished.catch(() => undefined))));
}

/** Serious and critical violations on the page, or only inside the element `only` matches. */
export async function seriousViolations(page: Page, only?: string): Promise<string[]> {
  // Let fades finish first (with reduced motion a sheet still fades in for --dur-fade): axe
  // would measure the contrast of a half-transparent sheet.
  await settled(page);
  const builder = new AxeBuilder({ page }).exclude('.market-map__canvas').withTags(['wcag2a', 'wcag2aa', 'wcag21a', 'wcag21aa', 'wcag22aa']);
  const result = await (only ? builder.include(only) : builder).analyze();
  return result.violations
    .filter(v => v.impact === 'serious' || v.impact === 'critical')
    .map(v => `${v.id} (${v.impact}): ${v.nodes.slice(0, 3).map(n => n.target.join(' ')).join(' | ')}`);
}

/**
 * Checks the page as it is now in light and in dark, for states a spec reaches only on the
 * way (a guest's form, an invitation link): the scheme follows the media query, so the page
 * is not loaded again. Leaves the page in light.
 */
export async function expectAccessibleInBothSchemes(page: Page): Promise<void> {
  const found: string[] = [];
  for (const scheme of schemes) {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    found.push(...(await seriousViolations(page)).map(v => `${scheme}: ${v}`));
  }

  await page.emulateMedia({ colorScheme: 'light' });
  expect(found).toEqual([]);
}
