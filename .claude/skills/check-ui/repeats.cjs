// Photographs what screenshots.cjs cannot see, every sheet of a page opened and every fold unfolded,
// and lists the texts a person reads more than once in the same view (see SKILL.md, "Repeated information").
// Usage: NODE_PATH=$(npm root -g) node .claude/skills/check-ui/repeats.cjs [baseUrl] [outputDir] [path ...]
// Default: http://localhost:5241, /tmp/dao-ui/views, the main pages and the first recipe.
// The list is a hint where to look, never a verdict: whether a repetition helps is judged on the picture.
const { chromium } = require('playwright');
const { mkdirSync } = require('node:fs');

const [baseUrl = 'http://localhost:5241', outDir = '/tmp/dao-ui/views', ...givenPaths] = process.argv.slice(2);
const viewport = { width: 390, height: 844 };

// Runs in the page. Reads the view as a person does: text only screen readers get does not count,
// nor do links and buttons that are the same control on every row ("Remove", "Edit").
function repeatedTexts(sheetId) {
  const root = sheetId ? document.getElementById(sheetId) : document.querySelector('main') ?? document.body;
  const shown = el => el.checkVisibility({ visibilityProperty: true, opacityProperty: true })
    && !el.closest('.visually-hidden, [aria-hidden="true"], script, style, option')
    && (sheetId ? el.closest('[popover]') === root : !el.closest('[popover]'));
  const controls = new Map();
  const texts = [];
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const el = walker.currentNode.parentElement;
    const text = walker.currentNode.textContent.replace(/\s+/g, ' ').trim();
    if (!text || !shown(el)) continue;
    const isAction = el.closest('button, .btn') !== null;
    if (isAction) controls.set(text, (controls.get(text) ?? 0) + 1);
    texts.push({ text, isAction });
  }
  const escape = s => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const found = new Map();
  for (const { text } of texts) {
    const phrase = text.replace(/^[\s,.:;()·–-]+|[\s,.:;()·–-]+$/g, '');
    if (found.has(phrase) || phrase.length > 80 || (phrase.match(/\p{L}/gu) ?? []).length < 4) continue;
    const word = new RegExp(`(?<![\\p{L}\\p{N}])${escape(phrase)}(?![\\p{L}\\p{N}])`, 'iu');
    const places = texts.filter(t => word.test(t.text));
    if (places.length > 1 && !places.every(t => t.isAction)) found.set(phrase, places.length);
  }
  return [...found].sort((a, b) => b[1] - a[1]);
}

(async () => {
  mkdirSync(outDir, { recursive: true });
  const browser = await chromium.launch();
  const context = await browser.newContext({ viewport, deviceScaleFactor: 2, isMobile: true, hasTouch: true, locale: 'de-CH' });
  const page = await context.newPage();

  let paths = givenPaths;
  if (paths.length === 0) {
    await page.goto(baseUrl + '/recipes');
    const recipe = await page.locator('a[href^="/recipe/"]').first().getAttribute('href').catch(() => null);
    paths = ['/', '/recipes', ...(recipe ? [recipe, `${recipe}/cook`] : []), '/week', '/shopping', '/shopping/pantry', '/shopping/markets',
      '/eating-out', '/eating-out/menu', '/eating-out/restaurants', '/diary', '/diary/report', '/week/menu', '/cookbook', '/import',
      '/profile', '/profile/areas', '/profile/person/standard', '/help', '/design'];
  }

  const report = async (label, sheetId) => {
    const repeats = await page.evaluate(repeatedTexts, sheetId);
    console.log(`${label}${repeats.length ? '' : '  nothing repeated'}`);
    for (const [text, times] of repeats) console.log(`    ${times}x  ${text}`);
  };

  for (const path of paths) {
    const response = await page.goto(baseUrl + path, { waitUntil: 'load' });
    const name = path === '/' ? 'start' : path.replace(/[^a-z0-9]+/gi, '-').replace(/^-|-$/g, '');
    await page.evaluate(() => document.fonts.ready);
    await page.evaluate(() => document.querySelectorAll('details').forEach(d => { d.open = true; }));
    await page.addStyleTag({ content: '.tabbar{display:none!important}*{transition:none!important;animation:none!important}' });
    await page.screenshot({ path: `${outDir}/${name}.png`, fullPage: true });
    await report(`${response?.status()} ${path} -> ${name}.png`, null);

    // One sheet per kind: the third dish of a week opens the same sheet as the first.
    const sheets = await page.evaluate(() => {
      const kinds = new Map();
      for (const sheet of document.querySelectorAll('[popover][id]')) {
        const id = sheet.getAttribute('id'); // a form's .id can be its field named "id"
        const kind = id.replace(/[0-9a-f]{8,}|\d+/g, '#');
        if (!kinds.has(kind)) kinds.set(kind, id);
      }
      return [...kinds.values()];
    });
    for (const id of sheets) {
      const opened = await page.evaluate(sheetId => {
        const sheet = document.getElementById(sheetId);
        const parents = [];
        for (let p = sheet?.parentElement?.closest('[popover]'); p; p = p.parentElement?.closest('[popover]')) parents.unshift(p);
        try { [...parents, sheet].forEach(s => s.matches(':popover-open') || s.showPopover()); } catch { return 0; }
        return sheet.checkVisibility() && sheet.innerText.trim() ? sheet.scrollHeight : 0;
      }, id);
      if (opened) {
        // A tall screen, so a long sheet shows as a whole.
        await page.setViewportSize({ width: viewport.width, height: Math.max(viewport.height, Math.ceil(opened * 1.3)) });
        const file = `${name}--${id}.png`;
        const pictured = await page.locator(`[id="${id}"]`).screenshot({ path: `${outDir}/${file}`, timeout: 5000 }).then(() => true, () => false);
        if (pictured) await report(`  sheet #${id} -> ${file}`, id);
        else console.log(`  sheet #${id}  NO PICTURE: it closed again, open it by hand`);
        await page.setViewportSize(viewport);
      }
      await page.evaluate(() => [...document.querySelectorAll(':popover-open')].reverse().forEach(s => s.hidePopover()));
    }
  }
  await browser.close();
})();
