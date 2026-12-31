// Phone screenshots of the running DAOlicious app (see SKILL.md).
// Usage: node .claude/skills/check-ui/screenshots.cjs [baseUrl] [outputDir] [path ...]
// Default: http://localhost:5241, /tmp/dao-ui, paths "/", "/recipes", "/recipes?showRed=true", first recipe page, /profile, /help, /import, /design.
// Per path, device (phone 390x844 @2x, desktop 1440x900 with prefix "desktop-") and theme: <name>-<theme>-screen.png (first screen, as on the phone) and
// <name>-<theme>-full.png (whole page, fixed tab bar hidden).
const { chromium } = require('playwright');
const { mkdirSync } = require('node:fs');

(async () => {

const [baseUrl = 'http://localhost:5241', outDir = '/tmp/dao-ui', ...extraPaths] = process.argv.slice(2);
mkdirSync(outDir, { recursive: true });

const browser = await chromium.launch();
const errors = [];
// Phone (main use) and desktop (the app is also used on wide screens).
const devices = [
  { tag: '', viewport: { width: 390, height: 844 }, deviceScaleFactor: 2, isMobile: true, hasTouch: true },
  { tag: 'desktop-', viewport: { width: 1440, height: 900 }, deviceScaleFactor: 1, isMobile: false, hasTouch: false },
];
for (const device of devices)
for (const scheme of ['light', 'dark']) {
  const { tag, ...options } = device;
  const context = await browser.newContext({ ...options, colorScheme: scheme });
  const page = await context.newPage();
  page.on('console', (m) => m.type() === 'error' && errors.push(`${tag}${scheme}: ${m.text()}`));

  let paths = extraPaths;
  if (paths.length === 0) {
    await page.goto(baseUrl + '/recipes');
    const first = await page.locator('a[href^="/recipe/"]').first().getAttribute('href').catch(() => null);
    paths = ['/', '/recipes', '/recipes?showRed=true', ...(first ? [first] : []), '/profile', '/help', '/import', '/design'];
  }

  for (const path of paths) {
    const response = await page.goto(baseUrl + path, { waitUntil: 'networkidle' });
    const name = tag + (path === '/' ? 'start' : path.replace(/[^a-z0-9]+/gi, '-').replace(/^-|-$/g, '')) + `-${scheme}`;
    await page.screenshot({ path: `${outDir}/${name}-screen.png` });
    await page.addStyleTag({ content: '.tabbar{display:none!important}' });
    await page.screenshot({ path: `${outDir}/${name}-full.png`, fullPage: true });
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
    console.log(`${response?.status()} ${path} (${tag}${scheme})${overflow ? '  ⚠ horizontal scrolling' : ''} -> ${outDir}/${name}-{screen,full}.png`);
  }
  await context.close();
}
await browser.close();
if (errors.length) console.log('Console errors:\n' + errors.join('\n'));
})();
