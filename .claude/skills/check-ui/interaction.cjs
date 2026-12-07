// Flicker check: clicks the main paths and reports per path whether the page did a
// full reload (should not), where the scroll ended and the layout shift (CLS, should be 0).
// Usage: NODE_PATH=$(npm root -g) node .claude/skills/check-ui/interaction.cjs [baseUrl]
// Needs the demo app (skill check-ui, step 1) on a fresh seed: the setup paths expect one person,
// the group paths at the end add a second one themselves.
const { chromium } = require('playwright');

const base = process.argv[2] || 'http://localhost:5241';

// [name, start page, locator of the element to click, optional preparation (fill a field,
// open a <details>)]. Paths run in order and share server state. Add new paths here.
const paths = [
  ['Filter all', '/', p => p.locator('.segmented a', { hasText: 'Alle' })],
  ['Open recipe', '/', p => p.locator('.list a').first()],
  ['Tab settings', '/', p => p.locator('.tabbar a[href="/profile"]')],
  ['Theme dark', '/profile', p => p.locator('a.segmented__item', { hasText: 'Dunkel' })],
  ['Open person', '/profile', p => p.locator('a.row[href^="/profile/person/"]').first()],
  // "Mag nicht": Enter turns the word into a chip without a request, then save.
  ['Dislike chip', '/profile/person/neu', p => p.locator('.dislikes__chip').first(), async p => { await p.fill('[data-dislikes-input]', 'Oliven'); await p.press('[data-dislikes-input]', 'Enter'); }],
  ['Save person', '/profile', p => p.locator('form[action="/profile/speichern"] .person-form__footer button'), async p => { await p.locator('a.row[href^="/profile/person/"]').first().click(); await p.waitForURL(/person/); await p.locator('.person-form__footer button').waitFor(); }],
  ['Help button', '/', p => p.locator('a.topbar__help')],
  ['Accent plum', '/profile', p => p.locator('a.accent-picker__item', { hasText: 'Pflaume' })],
  ['Today for', '/', p => p.locator('.audience button.chip').last()],
  ['Plus import', '/', p => p.locator('a.icon-btn[href="/import"]')],
  // "No medical promise" and "What's new": first-visit cards away, hint switch on the help page (no reload, same place).
  ['Disclaimer got it', '/', p => p.locator('.disclaimer-hint a[href^="/hinweis/verstanden"]')],
  // First-visit setup (while only "Standard" exists): "Later" in this browser, then save for everyone.
  ['Setup later', '/', p => p.locator('.setup-hint a[href^="/einrichten/spaeter"]'), async p => {
    await p.locator('.disclaimer-hint a[href^="/hinweis/verstanden"]').click();
    await p.locator('.setup-hint').waitFor({ timeout: 3000 }).catch(() => {});
  }],
  ['Setup save', '/', p => p.locator('.setup-hint button[type=submit]'), async p => {
    await p.locator('.disclaimer-hint a[href^="/hinweis/verstanden"]').click();
    await p.locator('.setup-hint').waitFor({ timeout: 3000 }).catch(() => {});
    if (await p.locator('#setup-name').count()) await p.fill('#setup-name', 'Kim');
  }],
  ['Hide news hint', '/', p => p.locator('.news-hint__close'), async p => {
    await p.locator('.disclaimer-hint a[href^="/hinweis/verstanden"]').click();
    const later = p.locator('.setup-hint a[href^="/einrichten/spaeter"]');
    if (await later.count()) await later.click();
    await p.locator('.news-hint__close').waitFor();
  }],
  ['Hint switch', '/hilfe', p => p.locator('label[for="news-hint-toggle"]')],
  ['Start tour', '/hilfe', p => p.locator('a[href="/?tour=start"]')],
  ['Import status', '/import', p => p.locator('a.row--compact').first()],
  // Shopping list: put a recipe on it, then the list's own actions in order.
  ['Tab shopping', '/', p => p.locator('.tabbar a[href="/einkauf"]')],
  ['Add to list', '/recipe/red-shakshuka', p => p.locator('form[action="/einkauf/rezept"] button')],
  ['Own entry', '/einkauf', p => p.locator('.shop-add button[type=submit]'), p => p.fill('#shop-add-name', 'Brot')],
  ['Check off', '/einkauf', p => p.locator('[aria-label="Noch einkaufen"] .shop-item').first()],
  ['Uncheck', '/einkauf', p => p.locator('.shop-done .shop-item').first(), p => p.locator('.shop-done__summary').click()],
  ['Check off bread', '/einkauf', p => p.locator('.shop-item', { hasText: 'Brot' })],
  ['Remove done', '/einkauf', p => p.locator('form[action="/einkauf/erledigte-entfernen"] button'), p => p.locator('.shop-done__summary').click()],
  ['Remove recipe', '/einkauf', p => p.locator('.shop-recipe form button').first()],
  ['Add to list again', '/recipe/red-shakshuka', p => p.locator('form[action="/einkauf/rezept"] button')],
  // Markets: favourite from the list (the map stays, no reload).
  ['Market favourite', '/einkauf/maerkte', p => p.locator('.market__fav').first()],
  // Cooking mode: open it, page forward, tick off, start a timer (all without a reload).
  ['Cooking mode', '/recipe/yellow-kartoffelgratin', p => p.locator('a.cook-cta')],
  ['Cook tick off', '/recipe/yellow-kartoffelgratin/kochen', p => p.locator('.cook-step.is-current [data-cook-check]').first()],
  ['Cook next', '/recipe/yellow-kartoffelgratin/kochen', p => p.locator('.cook-step.is-current a.btn--primary')],
  ['Cook timer', '/recipe/yellow-kartoffelgratin/kochen#schritt-6', p => p.locator('.cook-step.is-current .timer-chip')],
  ['Clear list', '/einkauf', p => p.locator('form[action="/einkauf/leeren"] button'), p => p.locator('summary', { hasText: 'Liste leeren' }).click()],
  // Groups need two people, and the first-visit setup above needs exactly one, so these come
  // last: add a second person, add a group with both, then open and save it from the overview.
  ['Add person', '/profile/person/neu', p => p.locator('form[action="/profile/speichern"] .person-form__footer button'), p => p.fill('#name', 'Robin')],
  ['Add group', '/profile/gruppe/neu', p => p.locator('form[action="/gruppen/speichern"] .person-form__footer button'), async p => {
    await p.fill('#group-name', 'Abendessen');
    for (const member of await p.locator('input[name="member"]').all()) await member.check();
  }],
  ['Open group', '/profile', p => p.locator('a.row[href^="/profile/gruppe/"]').first()],
  ['Save group', '/profile', p => p.locator('form[action="/gruppen/speichern"] .person-form__footer button'), async p => {
    await p.locator('a.row[href^="/profile/gruppe/"]').first().click();
    await p.waitForURL(/gruppe/);
    await p.locator('.person-form__footer button').first().waitFor();
  }],
];

(async () => {
  const browser = await chromium.launch();
  let bad = 0;
  for (const [name, start, target, prepare] of paths) {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 } });
    await page.addInitScript(() => {
      window.__cls = 0;
      new PerformanceObserver(list => {
        for (const e of list.getEntries()) if (!e.hadRecentInput) window.__cls += e.value;
      }).observe({ type: 'layout-shift', buffered: true });
    });
    try {
      await page.goto(base + start);
      await page.waitForLoadState('networkidle');
      if (prepare) {
        await prepare(page);
        await page.evaluate(() => { window.__cls = 0; }); // measure the flow, not its setup
      }
      const el = target(page);
      if (await el.count() === 0) { console.log(`${name.padEnd(20)} skipped (element missing)`); continue; }
      await el.scrollIntoViewIfNeeded();
      await page.evaluate(() => { window.__marker = 1; });
      const before = await page.evaluate(() => scrollY);
      await el.click();
      await page.waitForTimeout(1200);
      await page.waitForLoadState('networkidle');
      const r = await page.evaluate(() => ({
        reload: window.__marker !== 1, y: scrollY, cls: +window.__cls.toFixed(3), url: location.pathname + location.search,
      }));
      if (r.reload || r.cls > 0) bad++;
      console.log(`${name.padEnd(20)} fullReload=${r.reload} scroll ${before}->${r.y} cls=${r.cls} ${r.url}`);
    } catch (e) {
      bad++;
      console.log(`${name.padEnd(20)} ERROR ${e.message.split('\n')[0]}`);
    } finally {
      await page.close();
    }
  }
  await browser.close();
  console.log(bad ? `${bad} path(s) with reload, layout shift or error` : 'All paths calm');
  process.exit(bad ? 1 : 0);
})();
