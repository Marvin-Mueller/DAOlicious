import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll } from './fixtures';

// App shell (ADR 0085, docs/features/redesign.md, css/shell.css, js/shell.js): the large title moves
// into the top bar once it scrolls away, the tab bar shrinks to one round button while
// scrolling down a long page and opens again on a tap, and wide screens get the nav as a
// glass rail on the left.
test('Shell: compact title and a tab bar that shrinks while scrolling', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the shrinking tab bar is a phone thing');
  await page.goto('/shopping');
  const root = page.locator('html');
  const title = page.locator('.topbar__title');
  await expect(root).not.toHaveAttribute('data-edge-title');

  // Make the page long enough to scroll well past the threshold.
  await page.evaluate(() => {
    const filler = document.createElement('div');
    filler.style.height = '2000px';
    document.querySelector('.main')!.append(filler);
  });
  for (let i = 0; i < 4; i++) {
    await page.mouse.wheel(0, 250);
    await page.waitForTimeout(100);
  }
  await expect(root).toHaveAttribute('data-edge-title', '');
  await expect(title).toHaveText(await page.locator('.main h1').innerText());
  await expect(root).toHaveAttribute('data-tabbar', 'min');
  const bar = page.locator('nav.tabbar');
  await expect.poll(async () => (await bar.boundingBox())!.width).toBeLessThan(80);
  await expect(bar.locator('.nav-item.active')).toBeVisible();

  // As in the prototype: a short scroll up keeps it shrunk; the round search sits beside it.
  await page.mouse.wheel(0, -200);
  await page.waitForTimeout(200);
  await expect(root).toHaveAttribute('data-tabbar', 'min');
  const search = page.locator('[data-fsearch]');
  await expect(search).toBeVisible();

  // A tap opens the bar again and stays on the page.
  await bar.click({ position: { x: 20, y: 20 } });
  await expect(root).not.toHaveAttribute('data-tabbar');
  await expect(page).toHaveURL(/\/shopping$/);
  await expect(search).toBeHidden();
  await expectNoHorizontalScroll(page);

  // A second tap on the tab you are on scrolls to the top and stays on the page.
  // Dispatched: a real click lets Playwright nudge the scroll, which shrinks the bar again.
  expect(await page.evaluate(() => window.scrollY)).toBeGreaterThan(100);
  const entries = await page.evaluate(() => history.length);
  let loads = 0;
  page.on('request', r => { if (new URL(r.url()).pathname === '/shopping') loads++; });
  await bar.locator('.nav-item.active').dispatchEvent('click');
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
  await expect(page).toHaveURL(/\/shopping$/);
  expect(await page.evaluate(() => history.length)).toBe(entries);
  expect(loads).toBe(0);
});

test('Shell: the nav is a rail on the left on wide screens', async ({ page, isMobile }) => {
  test.skip(isMobile, 'the rail shows on wide screens only');
  await page.goto('/week');
  const rail = page.locator('nav.tabbar');
  await expect(rail).toBeVisible();
  const box = (await rail.boundingBox())!;
  expect(box.x).toBeLessThan(40);
  expect(box.height).toBeGreaterThan(box.width * 3);
  await expect(rail.locator('.nav-item.active')).toHaveAttribute('href', '/week');
  // The page sits beside it, never under it.
  const main = (await page.locator('main.main').boundingBox())!;
  expect(main.x).toBeGreaterThanOrEqual(box.x + box.width);
  await expectNoHorizontalScroll(page);
});

test('Help is in the settings, offers the tour of the page they were opened from, and the help page can be searched', async ({ page }) => {
  await page.goto('/week');
  await openHelp(page);
  await expect(page).toHaveURL(/\/help\?from=%2Fweek$/);
  const here = page.locator('.help-here');
  await expect(here.getByText('Wochenplan')).toBeVisible();

  const search = page.getByRole('searchbox', { name: 'Hilfe durchsuchen' });
  await search.fill('Laktose');
  await expect(page.getByRole('link', { name: /Wie viel Laktose geht/ })).toBeVisible();
  await expect(page.getByRole('link', { name: /Datenschutz/ })).toBeHidden();
  await search.fill('xyzxyz');
  await expect(page.getByText('Nichts gefunden.')).toBeVisible();
  await search.fill('');

  await here.getByRole('link', { name: 'Zeig’s mir' }).click();
  await expect(page).toHaveURL(/\/week/);
  await expect(page.getByText('Deine Woche')).toBeVisible();
});

test('Shell: no logo row; the large title shares the line with the profile button', async ({ page }) => {
  await page.goto('/week');
  await expect(page.locator('.topbar .brand')).toBeHidden();
  const me = (await page.locator('.topbar__me').boundingBox())!;
  const title = (await page.locator('.main h1').boundingBox())!;
  // Same line on every width (the rail holds only the tabs): the title's middle is level
  // with the button's, and the button is to its right.
  expect(Math.abs((title.y + title.height / 2) - (me.y + me.height / 2))).toBeLessThan(12);
  expect(title.x + title.width).toBeLessThan(me.x);
  // The profile button shows the household's first person's initial, signed in or not.
  await expect(page.locator('.topbar__me .avatar')).toHaveText(/^\S$/);
  await expectNoHorizontalScroll(page);
});

const openHelp = async (page: Page) => {
  await page.locator('.topbar__me').click();
  await page.getByTestId('help-row').click();
};

// Sub-pages with a way back: no tab bar on phones, the rail stays on wide screens (prototype).
const expectSubPageBar = async (page: Page, isMobile: boolean) => {
  await expect(page.locator('.back-link')).toBeVisible();
  await expect(page.locator('nav.tabbar')).toBeVisible({ visible: !isMobile });
};

test('Help is a sub-page of the settings: back leads to them and on to the page, no tab bar, logo and version at the bottom', async ({ page, isMobile }) => {
  await page.goto('/week');
  await openHelp(page);
  await expect(page).toHaveURL(/\/help\?from=%2Fweek/);
  await expectSubPageBar(page, isMobile);
  await expect(page.locator('.help-version')).toBeVisible();
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/profile$/);
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/week$/);
});

test('Help leads into the settings without closing a circle: back still ends on the page before', async ({ page }) => {
  await page.goto('/week');
  await openHelp(page);
  await expect(page).toHaveURL(/\/help\?from=%2Fweek/);
  // Any link of the help page into the settings, as "Show me" of a change that sits there.
  await page.locator('.help-version').evaluate(below => {
    const link = Object.assign(document.createElement('a'), { href: '/profile', textContent: 'x' });
    below.append(link);
    link.click();
  });
  await expect(page).toHaveURL(/\/profile$/);
  await expect(page.locator('[data-settings-back]')).toHaveAttribute('href', '/week');
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/week$/);
});

test('Settings are a sub-page: back to where they were opened, also after a person page', async ({ page, isMobile }) => {
  await page.goto('/recipes?sort=zeit');
  await page.locator('.topbar__me').click();
  await expect(page).toHaveURL(/\/profile$/);
  await expectSubPageBar(page, isMobile);
  await expectNoHorizontalScroll(page);

  // Help comes first, then the look, the household after it.
  const look = (await page.getByTestId('look-row').boundingBox())!;
  expect((await page.getByTestId('help-row').boundingBox())!.y).toBeLessThan(look.y);
  expect(look.y).toBeLessThan((await page.getByTestId('language-row').boundingBox())!.y);
  if (isMobile) expect(look.y).toBeLessThan((await page.getByTestId('household-people').boundingBox())!.y);
  await expect(page.locator('[data-testid="household-people"] a[href="/profile/person/standard"]')).toContainText('Histamin, Laktose');

  await page.locator('a.row[href="/profile/person/standard"]').click();
  await expect(page).toHaveURL(/\/profile\/person\/standard$/);
  await expectSubPageBar(page, isMobile);
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/profile$/);
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/recipes\?sort=zeit$/);
  await expect(page.locator('nav.tabbar')).toBeVisible();
});

test('Settings opened by their address lead back to the start page', async ({ page }) => {
  await page.goto('/profile');
  await page.locator('.back-link').click();
  await expect(page.locator('.nav-item[href="/"]')).toHaveAttribute('aria-current', 'page');
});

test('Settings lead back to the page of the latest way in, whichever link it was', async ({ page }) => {
  await page.goto('/week');
  await page.locator('.topbar__me').click();
  await page.locator('[data-settings-back]').click();
  await expect(page).toHaveURL(/\/week$/);

  // Another way in, from another page straight to a person, as a recipe's link to what they do not
  // tolerate. "+ Person" under "Heute für" has its own way back, so here it is a plain link.
  await page.locator('.nav-item[href="/recipes"]').click();
  await expect(page.locator('.nav-item[href="/recipes"]')).toHaveAttribute('aria-current', 'page');
  // The mark on the tab can come before the page: the address says that it is there.
  await expect(page).toHaveURL(/\/recipes$/);
  await page.locator('a.person-pick--add').first().evaluate((link: HTMLAnchorElement) => {
    link.href = '/profile/person/new';
    link.click();
  });
  await expect(page).toHaveURL(/\/profile\/person\/new$/);
  await page.reload();
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/profile$/);
  await expect(page.locator('[data-settings-back]')).toHaveAttribute('href', '/recipes');

  // By address: what an earlier visit stored no longer counts.
  await page.goto('/week');
  await page.locator('.topbar__me').click();
  await expect(page.locator('[data-settings-back]')).toHaveAttribute('href', '/week');
  await page.goto('/shopping');
  await page.goto('/profile');
  await expect(page.locator('[data-settings-back]')).toHaveAttribute('href', '/');
});

test('A page opened from the settings is not their way out', async ({ page }) => {
  await page.goto('/week');
  await page.locator('.topbar__me').click();
  await expect(page).toHaveURL(/\/profile$/);
  // Help with its own way back, then the browser's back.
  const help = page.getByTestId('help-row');
  await help.click();
  await expect(page).not.toHaveURL(/\/profile$/);
  await page.locator('.back-link').click();
  await expect(page.locator('[data-settings-back]')).toHaveAttribute('href', '/week');
  await help.click();
  await expect(page).not.toHaveURL(/\/profile$/);
  await page.goBack();
  await expect(page.locator('[data-settings-back]')).toHaveAttribute('href', '/week');
});

test('Sub-pages without a tab bar keep no room for one on phones', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'Phone only: wider screens have the rail.');
  for (const path of ['/help', '/profile', '/profile/person/standard']) {
    await page.goto(path);
    expect(await page.locator('.main').evaluate(el => parseFloat(getComputedStyle(el).paddingBottom))).toBe(32);
    expect(await page.evaluate(() => parseFloat(getComputedStyle(document.documentElement).scrollPaddingBottom))).toBeLessThan(40);
  }
});

test('Sub-pages on the phone: the nav bar holds back and the title, no profile button', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'Phone only: wider screens keep them on the rail side.');
  await page.goto('/roadmap');
  await expect(page.locator('.back-link')).toBeVisible();
  await expect(page.locator('.topbar__me')).toBeHidden();
  await page.goto('/week');
  await expect(page.locator('.topbar__me')).toBeVisible();
});

test('Tabs keep their place: back on a tab, its page is where it was left', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the tab bar is the phone nav');
  // The demo household has few recipes: a low window, so the list is long enough to scroll.
  await page.setViewportSize({ width: 412, height: 480 });
  await page.goto('/recipes');
  await page.mouse.wheel(0, 600);
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBeGreaterThan(300);
  const bar = page.locator('nav.tabbar');
  if (await page.locator('html').getAttribute('data-tabbar') === 'min') {
    await bar.click({ position: { x: 20, y: 20 } });
    await expect(page.locator('html')).not.toHaveAttribute('data-tabbar');
  }
  // Where the page is when the tab is left (a busy page can still settle after the wheel).
  const left = await page.evaluate(() => window.scrollY);
  // Dispatched, so Playwright does not scroll on the way and shrink the bar again.
  await bar.getByRole('link', { name: 'Woche' }).dispatchEvent('click');
  await expect(page).toHaveURL(/\/week$/);
  await expect(bar.getByRole('link', { name: 'Woche' })).toHaveAttribute('aria-current', 'page');
  await bar.getByRole('link', { name: 'Rezepte' }).dispatchEvent('click');
  await expect(page).toHaveURL(/\/recipes$/);
  // Other specs add people meanwhile, which can make the list shorter than when it was left.
  await expect.poll(() => page.evaluate(spot => window.scrollY - Math.min(spot, document.documentElement.scrollHeight - window.innerHeight), left)).toBeGreaterThan(-40);
});

test('On a filtered list the tab goes back to its plain start', async ({ page, isMobile }) => {
  test.skip(!isMobile, 'the tab bar is the phone nav');
  // The demo household has few recipes: a low window, so the list is long enough to scroll.
  await page.setViewportSize({ width: 412, height: 480 });
  await page.goto('/recipes?show=all');
  await page.mouse.wheel(0, 600);
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBeGreaterThan(300);
  const bar = page.locator('nav.tabbar');
  if (await page.locator('html').getAttribute('data-tabbar') === 'min') {
    await bar.click({ position: { x: 20, y: 20 } });
    await expect(page.locator('html')).not.toHaveAttribute('data-tabbar');
  }
  await bar.getByRole('link', { name: 'Rezepte' }).dispatchEvent('click');
  await expect(page).toHaveURL(/\/recipes$/);
  await expect.poll(() => page.evaluate(() => window.scrollY)).toBe(0);
});
