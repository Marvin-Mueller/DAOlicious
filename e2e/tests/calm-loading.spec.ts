import { test, expect } from './fixtures';
import path from 'node:path';

// Loading without jumps (css/calm-loading.css, js/calm-loading.js): a filter change
// keeps the old recipes in view until the new ones are there, a photo on its way shows the calm
// placeholder and fades in once (never again in the same tab), a toast with an action holds while
// someone is on it, and the catalogue shows the loading shapes.

// Held answers come from page.route, which the service worker would bypass.
test.use({ serviceWorkers: 'block' });

const photo = path.join(__dirname, '..', '..', 'src', 'DAOlicious.Web', 'wwwroot', 'favicon.png');

test('A filter change keeps the old recipes until the new ones are there', async ({ page }) => {
  await page.goto('/recipes');
  const rows = page.locator('[data-results] a.row');
  const before = await rows.count();
  expect(before).toBeGreaterThan(0);

  // Hold the answer for "Alle" a moment, like a slow network.
  let release: () => void = () => {};
  const held = new Promise<void>(resolve => { release = resolve; });
  await page.route(url => url.pathname === '/recipes' && url.searchParams.get('showRed') === 'true', async route => {
    await held;
    await route.continue();
  });

  // "Zeigen: Alle" sits in the filter sheet (docs/features/redesign.md).
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  await page.locator('#filter-sheet label.segmented__item', { hasText: 'Alle' }).click();
  await page.locator('#filter-sheet [data-filter-apply]').click();
  // While waiting: the old list stays, dimmed, never blank.
  await expect(page.locator('[data-results]')).toHaveAttribute('data-stale', '');
  await expect(rows).toHaveCount(before);

  release();
  await expect(page).toHaveURL(/showRed=true/);
  await expect(page.locator('[data-results]')).not.toHaveAttribute('data-stale', '');
  expect(await rows.count()).toBeGreaterThanOrEqual(before);
});

test('A photo fades in once and is simply there the next time', async ({ page }) => {
  let release: () => void = () => {};
  const held = new Promise<void>(resolve => { release = resolve; });
  await page.route('**/calm-loading-test.png', async route => {
    await held;
    await route.fulfill({ path: photo, contentType: 'image/png' });
  });
  await page.goto('/recipes');

  const add = (id: string) => page.evaluate(id => {
    const img = document.createElement('img');
    img.id = id;
    img.alt = '';
    img.setAttribute('data-calm-photo', '');
    img.width = 56;
    img.height = 56;
    img.src = '/calm-loading-test.png';
    document.querySelector('main')!.append(img);
  }, id);

  await add('first');
  await expect(page.locator('#first')).toHaveAttribute('data-photo', 'wait');
  release();
  // Loaded: it fades in and then carries no loading state at all.
  await expect(page.locator('#first')).not.toHaveAttribute('data-photo', /.*/);

  // The same photo again (back, a filter change): no placeholder, no fade.
  await page.evaluate(() => {
    const w = window as unknown as { __marks: string[] };
    w.__marks = [];
    new MutationObserver(rs => rs.forEach(r => {
      const el = r.target as Element;
      if (el.id === 'second' && el.hasAttribute('data-photo')) w.__marks.push(el.getAttribute('data-photo')!);
    })).observe(document.body, { subtree: true, attributes: true, attributeFilter: ['data-photo'] });
  });
  await add('second');
  await expect.poll(() => page.locator('#second').evaluate(img => (img as HTMLImageElement).complete)).toBe(true);
  expect(await page.evaluate(() => (window as unknown as { __marks: string[] }).__marks)).toEqual([]);
});

test('A toast with an action holds while someone is on it', async ({ page }) => {
  await page.goto('/recipes');
  await page.evaluate(() => {
    const toast = document.createElement('div');
    toast.className = 'notice notice--success notice--toast';
    toast.setAttribute('role', 'status');
    toast.innerHTML = '<div class="notice__body"><span>Gelöscht</span>'
      + '<form class="notice__action"><button type="button" class="btn btn--quiet">Rückgängig</button></form></div>';
    document.querySelector('main')!.append(toast);
  });
  const toast = page.locator('main .notice--toast').last();
  // The run-out (toast-out) is what must hold; the entry has long finished.
  const states = () => toast.evaluate(el => el.getAnimations()
    .filter(a => (a as CSSAnimation).animationName === 'toast-out').map(a => a.playState));

  await expect(toast).toBeVisible();
  expect(await toast.evaluate(el => getComputedStyle(el).pointerEvents)).toBe('auto');
  await toast.locator('button').focus();
  await expect.poll(states).toEqual(['paused']);

  await toast.locator('button').blur();
  await expect.poll(states).toEqual(['running']);
});

test('The catalogue shows the loading shapes, hidden from screen readers', async ({ page }) => {
  await page.goto('/design');
  const shapes = page.locator('.ds-loading .loading-shape');
  await expect(shapes).toHaveCount(3);
  for (const shape of await shapes.all()) await expect(shape).toHaveAttribute('aria-hidden', 'true');
});
