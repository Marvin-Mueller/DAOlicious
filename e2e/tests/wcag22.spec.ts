import { test, expect } from './fixtures';
import { settled } from './axe';

// The WCAG 2.2 criteria axe cannot measure (axe.ts checks target size): focus that disappears
// behind the floating bars (2.4.11) and motion with "reduce motion" switched on (2.3.3).

// Every test only looks at its own page, so the CI parts can share this long file.
test.describe.configure({ mode: 'parallel' });
test.skip(({ isMobile }) => !isMobile, 'Phone only: the floating tab bar and the sticky top bar cover the page there.');

const bars = '.tabbar, .topbar, [data-section-dock]';

const tabPages = ['/', '/recipes', '/shopping', '/week', '/journey', '/profile', '/diary', '/import', '/help', '/recipe/green-haehnchen-reis', '/knowledge/dao'];

for (const path of tabPages) {
  test(`Tabbing through ${path} never hides the focus behind a bar`, async ({ page }) => {
    await page.goto(path);
    await page.waitForLoadState('networkidle');
    const hidden: string[] = [];
    // Down the page and back up: going back, the browser scrolls the focus to the top edge,
    // where the sticky top bar is.
    for (let i = 0; i < 80; i++) {
      await page.keyboard.press(i < 50 ? 'Tab' : 'Shift+Tab');
      // A bar that grows or shrinks on the way covers its neighbour for a moment; what counts is where it ends up.
      await settled(page);
      const covered = await page.evaluate(selector => {
        const el = document.activeElement as HTMLElement | null;
        if (!el || el === document.body) return null;
        const box = el.getBoundingClientRect();
        if (box.width === 0 || box.height === 0) return null;
        // Hidden means: the whole element lies under a bar it does not belong to, and the bar
        // is on top there (a skip link above the top bar is fine).
        const hit = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
        const bar = hit?.closest<HTMLElement>(selector);
        if (!bar || bar.contains(el) || el.contains(hit)) return null;
        const b = bar.getBoundingClientRect();
        const inside = box.top >= b.top && box.bottom <= b.bottom && box.left >= b.left && box.right <= b.right;
        return inside ? `${el.tagName} "${(el.textContent || el.getAttribute('aria-label') || '').trim().slice(0, 30)}" under .${bar.classList[0]}` : null;
      }, bars);
      if (covered) hidden.push(covered);
    }
    expect([...new Set(hidden)]).toEqual([]);
  });
}

test('Reduced motion: nothing slides, scales or spins, only fades', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  // Every animation and transition that starts, page moves (view transitions) included.
  await page.addInitScript(() => {
    // Kept in sessionStorage: this script runs again on every full page load, and what moved on
    // an earlier page must not be lost.
    const w = window as unknown as { moving: string[] };
    w.moving = JSON.parse(sessionStorage.getItem('moving') ?? '[]');
    const record = (entry: string) => {
      w.moving.push(entry);
      sessionStorage.setItem('moving', JSON.stringify(w.moving));
    };
    const seen = new WeakSet<Animation>();
    const watch = () => {
      for (const a of document.getAnimations()) {
        if (seen.has(a)) continue;
        seen.add(a);
        const timing = a.effect?.getComputedTiming();
        // Scroll-driven animations have no duration; they follow the finger, not a clock.
        if (!timing || !(Number(timing.duration) > 0)) continue;
        const effect = a.effect as KeyframeEffect;
        const props = [...new Set(effect.getKeyframes().flatMap(k => Object.keys(k)))]
          .filter(p => !['offset', 'computedOffset', 'easing', 'composite', 'opacity'].includes(p));
        const name = (a as CSSAnimation).animationName ?? (a as CSSTransition).transitionProperty;
        if (props.length) record(`${name} (${props.join(', ')}) on ${effect.target?.className ?? ''}${effect.pseudoElement ?? ''}`);
      }
      requestAnimationFrame(watch);
    };
    requestAnimationFrame(watch);
  });

  await page.goto('/recipes');
  await page.waitForLoadState('networkidle');
  await page.mouse.wheel(0, 1500);
  await page.mouse.wheel(0, -1500);
  await page.locator('a[href^="/recipe/"]').first().click();
  await expect(page.locator('.verdict-panel')).toBeVisible();
  await page.goBack();
  await page.locator('.tabbar a[href="/week"]').click();
  await expect(page).toHaveURL(/\/week/);
  // The address changes before the page does: a sheet picked too early belongs to the list.
  // Attached, not visible: with nothing planned the bar is empty and has no height.
  await expect(page.locator('main .plan-nav')).toBeAttached();
  const sheet = await page.evaluate(() => {
    const s = document.querySelector<HTMLElement>('.sheet[popover]');
    s?.showPopover();
    return s?.id ?? '';
  });
  expect(sheet).not.toBe('');
  await expect(page.locator(`#${sheet}`)).toBeVisible();

  expect(await page.evaluate(() => JSON.parse(sessionStorage.getItem('moving') ?? '[]'))).toEqual([]);
});
