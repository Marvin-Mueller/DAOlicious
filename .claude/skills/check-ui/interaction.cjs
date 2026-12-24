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
  ['Household button', '/', p => p.locator('a.topbar__me')],
  ['Theme dark', '/profile', p => p.locator('a.segmented__item', { hasText: 'Dunkel' })],
  ['Open person', '/profile', p => p.locator('a.row[href^="/profile/person/"]').first()],
  // "Mag nicht": Enter turns the word into a chip without a request, then save.
  ['Dislike chip', '/profile/person/new', p => p.locator('.chip-input__chip').first(), async p => { await p.fill('#dislikes-input', 'Oliven'); await p.press('#dislikes-input', 'Enter'); }],
  ['Save person', '/profile', p => p.locator('form[action="/profile/save"] .person-form__footer button'), async p => { await p.locator('a.row[href^="/profile/person/"]').first().click(); await p.waitForURL(/person/); await p.locator('.person-form__footer button').waitFor(); }],
  ['Help button', '/', p => p.locator('a.topbar__help')],
  ['Accent plum', '/profile', p => p.locator('a.accent-picker__item', { hasText: 'Pflaume' })],
  ['Today for', '/', p => p.locator('.audience button.chip').last(), async p => { await p.locator('.audience__pill').click(); }],
  ['Plus import', '/', p => p.locator('a.icon-btn[href="/import"]')],
  // "What's new": first-visit cards away, hint switch on the help page (no reload, same place).
  // First-visit setup (while only "Standard" exists): "Later" in this browser, then save for everyone.
  ['Setup later', '/', p => p.locator('.setup-hint a[href^="/setup/later"]'), async p => {
    await p.locator('.setup-hint').waitFor({ timeout: 3000 }).catch(() => {});
  }],
  ['Setup save', '/', p => p.locator('.setup-hint button[type=submit]'), async p => {
    await p.locator('.setup-hint').waitFor({ timeout: 3000 }).catch(() => {});
    if (await p.locator('#setup-name').count()) await p.fill('#setup-name', 'Kim');
  }],
  ['Hide news hint', '/', p => p.locator('.news-hint__close'), async p => {
    const later = p.locator('.setup-hint a[href^="/setup/later"]');
    if (await later.count()) await later.click();
    // A first visit has no news card: come back as someone who was last here in January.
    await p.context().addCookies([{ name: 'dao-news', value: '2026.01.01', url: base }]);
    await p.goto(base + '/');
    await p.locator('.news-hint__close').waitFor();
  }],
  ['Hint switch', '/help', p => p.locator('label[for="news-hint-toggle"]')],
  ['Start tour', '/help', p => p.locator('a[href="/?tour=start"]'), p => p.locator('#rundgaenge .fold__summary').click()],
  // Folded sections open in place, without a jump.
  ['Open help group', '/help', p => p.locator('#fragen > .fold > .fold__summary')],
  ['Open older news', '/news', p => p.locator('.fold__summary').first()],
  ['Open nutrition', '/recipe/yellow-kartoffelgratin', p => p.locator('.nutri .fold__summary')],
  ['Import status', '/import', p => p.locator('a.row--compact').first()],
  // Shopping list: put a recipe on it, then the list's own actions in order.
  ['Tab shopping', '/', p => p.locator('.tabbar a[href="/shopping"]')],
  ['Add to list', '/recipe/red-shakshuka', p => p.locator('button[form="shop-cta"]').first()],
  ['Own entry', '/shopping', p => p.locator('.shop-add button[type=submit]'), p => p.fill('#shop-add-name', 'Brot')],
  ['Check off', '/shopping', p => p.locator('[aria-label="Noch einkaufen"] .shop-item').first()],
  ['Uncheck', '/shopping', p => p.locator('.shop-done .shop-item').first(), p => p.locator('.shop-done__summary').click()],
  ['Check off bread', '/shopping', p => p.locator('.shop-item', { hasText: 'Brot' })],
  ['Remove done', '/shopping', p => p.locator('form[action="/shopping/remove-done"] button'), p => p.locator('.shop-done__summary').click()],
  ['Remove recipe', '/shopping', p => p.locator('.shop-recipe form button').first(), p => p.locator('.shop-recipes .fold__summary').click()],
  ['Add to list again', '/recipe/red-shakshuka', p => p.locator('button[form="shop-cta"]').first()],
  // Markets: favourite from the list (the map stays, no reload).
  ['Market favourite', '/shopping/markets', p => p.locator('.market__fav').first()],
  // Cooking mode: open it, page forward, tick off, start a timer (all without a reload).
  ['Cooking mode', '/recipe/yellow-kartoffelgratin', p => p.getByRole('group', { name: 'Aktionen' }).getByRole('link', { name: 'Kochen' })],
  ['Cook tick off', '/recipe/yellow-kartoffelgratin/cook', p => p.locator('.cook-step.is-current [data-cook-check]').first()],
  ['Cook next', '/recipe/yellow-kartoffelgratin/cook', p => p.locator('.cook-step.is-current a.btn--primary')],
  ['Cook timer', '/recipe/yellow-kartoffelgratin/cook#schritt-6', p => p.locator('.cook-step.is-current .timer-chip')],
  ['Clear list', '/shopping', p => p.locator('form[action="/shopping/clear"] button'), p => p.locator('summary', { hasText: 'Liste leeren' }).click()],
  // Menu to print: another look and the verdict switch keep the page in place. A look can move the
  // text inside the preview (photo or drawing): a small cls there is that layout, not a flicker.
  ['Plan dish', '/recipe/yellow-kartoffelgratin', p => p.locator('form[action="/week/plan"] button[type=submit]'), p => p.locator('.section-dock [data-tour="plan"]').click()],
  ['Menu design', '/week/menu', p => p.locator('.menu-designs__item', { hasText: 'Sommer' })],
  ['Menu verdicts', '/week/menu', p => p.locator('input[name="tolerance"][role="switch"]')],
  // Groups need two people, and the first-visit setup above needs exactly one, so these come
  // last: add a second person, add a group with both, then open and save it from the overview.
  ['Add person', '/profile/person/new', p => p.locator('form[action="/profile/save"] .person-form__footer button'), p => p.fill('#name', 'Robin')],
  ['Add group', '/profile/group/new', p => p.locator('form[action="/groups/save"] .person-form__footer button'), async p => {
    await p.fill('#group-name', 'Abendessen');
    for (const member of await p.locator('input[name="member"]').all()) await member.check();
  }],
  ['Open group', '/profile', p => p.locator('a.row[href^="/profile/group/"]').first()],
  ['Save group', '/profile', p => p.locator('form[action="/groups/save"] .person-form__footer button'), async p => {
    await p.locator('a.row[href^="/profile/group/"]').first().click();
    await p.waitForURL(/group/);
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
