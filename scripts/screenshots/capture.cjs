// README screenshots: fills the running demo app with a made-up household
// (scenario.cjs), takes phone and desktop shots in light and dark with the English UI,
// and frames them (compose.cjs) into docs/assets/. Started by scripts/screenshots.sh.
//   node scripts/screenshots/capture.cjs <base-url> <out-dir>
'use strict';

const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright');
const scenario = require('./scenario.cjs');
const compose = require('./compose.cjs');

const base = process.argv[2] ?? 'http://localhost:5299';
const out = path.resolve(process.argv[3] ?? 'docs/assets');
const PHONE = { width: 390, height: 844 };
const DESKTOP = { width: 1440, height: 900 };
const THEMES = ['light', 'dark'];

// One entry per feature in the README gallery. `scroll` brings a part of the page to
// the top of the first screen, `tap` opens a sheet; `heroOnly` shots appear only in the hero image.
const PHONE_SHOTS = [
  { name: 'today', path: '/' },
  { name: 'recipes', path: '/recipes', heroOnly: true },
  { name: 'recipe', path: scenario.RECIPES.gratin, heroOnly: true },
  { name: 'check', path: '/recipes?q=tomato&showRed=true', scroll: 'input[name=q]' },
  { name: 'why', path: scenario.RECIPES.gratin, tap: '.verdict-panel__why' },
  { name: 'person', path: '/profile/person/sam', scroll: 'legend:text("Allergies and more")' },
  { name: 'week', path: '/week' },
  { name: 'shopping', path: '/shopping' },
  { name: 'cooking', path: `${scenario.RECIPES.gratin}/cook` },
  { name: 'diary', path: '/diary' },
  { name: 'import', path: '/import' },
];
const DESKTOP_SHOTS = [{ name: 'desktop', path: scenario.RECIPES.gratin }];

async function newContext(browser, viewport, scheme, storageState) {
  const context = await browser.newContext({
    baseURL: base, viewport, deviceScaleFactor: 2, colorScheme: scheme, storageState,
    isMobile: viewport === PHONE, hasTouch: viewport === PHONE, locale: 'en-GB',
    timezoneId: process.env.SCREENSHOTS_ZONE,
  });
  await context.addCookies([{ name: 'dao-lang', value: 'en', url: base }]);
  return context;
}

async function shoot(page, shot) {
  await page.goto(base + shot.path);
  await page.waitForLoadState('networkidle');
  await page.evaluate(() => document.fonts.ready);
  if (shot.scroll) {
    const target = page.locator(shot.scroll).first();
    await target.evaluate((el) => window.scrollTo(0, el.getBoundingClientRect().top + window.scrollY - 84));
  }
  if (shot.tap) await page.locator(shot.tap).first().click();
  await page.waitForTimeout(400);
  return page.screenshot({ animations: 'disabled', caret: 'hide' });
}

async function personPath(page, name) {
  await page.goto(`${base}/profile`);
  return page.locator('a.row', { hasText: name }).first().getAttribute('href');
}

(async () => {
  const browser = await chromium.launch();
  const setup = await newContext(browser, PHONE, 'light');
  const page = await setup.newPage();
  page.on('pageerror', (e) => console.error('page error:', e.message));
  await page.goto(base);
  await scenario.run(page);
  const samPath = await personPath(page, 'Sam');
  const state = await setup.storageState();
  await setup.close();

  const shots = {};
  for (const theme of THEMES) {
    for (const [viewport, list] of [[PHONE, PHONE_SHOTS], [DESKTOP, DESKTOP_SHOTS]]) {
      const context = await newContext(browser, viewport, theme, state);
      const p = await context.newPage();
      for (const shot of list) {
        const target = shot.name === 'person' ? { ...shot, path: samPath } : shot;
        shots[`${shot.name}-${theme}`] = await shoot(p, target);
      }
      await context.close();
    }
  }

  fs.mkdirSync(path.join(out, 'screens'), { recursive: true });
  await compose.all(browser, base, shots, out, PHONE_SHOTS.filter((s) => !s.heroOnly).map((s) => s.name));
  await browser.close();
  console.log(`Screenshots written to ${out}`);
})().catch((e) => { console.error(e); process.exit(1); });
