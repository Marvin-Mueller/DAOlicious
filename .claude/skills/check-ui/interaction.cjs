// Flicker check: clicks the main paths and reports per path whether the page did a
// full reload (should not), where the scroll ended and the layout shift (CLS, should be 0), with
// the elements that moved. A path whose element is gone fails too: point it at today's page.
// Usage: NODE_PATH=$(npm root -g) node .claude/skills/check-ui/interaction.cjs [baseUrl]
// Needs the demo app started as in the skill check-ui, step 1, on a fresh seed: the setup paths expect one person,
// the group paths at the end add a second one themselves.
const { chromium } = require('playwright');

const base = process.argv[2] || 'http://localhost:5241';

// These move by design and push nothing around: the tab bar folds while scrolling, the basket
// bobs when the last item is ticked off. A shift of nothing but them is no flicker.
const movesOnPurpose = '.tabbar, .egg-basket';

// Opens the sheet a button points to and waits until it is there.
async function openSheet(page, id) {
  await page.locator(`button[popovertarget="${id}"]:visible`).first().click();
  await page.locator(`#${id}:popover-open`).waitFor();
  await page.waitForTimeout(600); // the sheet slides in
}

// A missed dish as a saved recipe, made once with the app's fixed drafting answer (SKILL.md, step 1).
async function openMissedDish(page) {
  const title = 'Moussaka mit Karotte';
  const recipe = page.locator('a.row[href^="/recipe/"]', { hasText: title }).first();
  await page.goto(`${base}/recipes?showRed=true&q=Moussaka`);
  if (!await recipe.count()) {
    await page.locator('form[data-comeback-offer] button[type=submit]').click();
    await page.waitForURL(/\/import\/draft\//, { timeout: 30000 });
    await page.fill('input[name="Form.Title"]', title);
    await page.locator('button[name="Form.Action"][value="save"]').click();
    await page.waitForURL(/\/recipe\//, { timeout: 30000 }); // the page of the import opens it by itself
    await page.goto(`${base}/recipes?showRed=true&q=Moussaka`);
  }
  const address = await recipe.getAttribute('href');
  await page.goto(`${base}${new URL(address, base).pathname}#versions`);
  await page.locator('form[data-comeback-ask] label.chip').first().waitFor();
}

// [name, start page, locator of the element to click, optional preparation (fill a field,
// open a sheet or a <details>)]. Hrefs and names stay put longer than visible texts. Paths run in order and share server state. Add new paths here.
const paths = [
  ['Filter all', '/recipes', p => p.locator('#filter-sheet label:has(input[name="showRed"][value="true"])'), p => openSheet(p, 'filter-sheet')],
  ['Open recipe', '/recipes', p => p.locator('a.row[href^="/recipe/"]:visible').first()],
  ['Household button', '/', p => p.locator('a.topbar__me')],
  ['Theme dark', '/profile', p => p.locator('#darstellung a[href*="mode=dunkel"]'), p => openSheet(p, 'darstellung')],
  ['Open person', '/profile', p => p.locator('a.row[href^="/profile/person/"]').first()],
  // "Mag nicht": Enter turns the word into a chip without a request, then save.
  ['Dislike chip', '/profile/person/new', p => p.locator('.chip-input__chip').first(), async p => { await openSheet(p, 'person-taste'); await p.fill('#dislikes-input', 'Oliven'); await p.press('#dislikes-input', 'Enter'); }],
  ['Taste taken back', '/design', p => p.locator('.taste-food').first()],
  ['Save person', '/profile', p => p.locator('form[action="/profile/save"] .person-form__footer button'), async p => { await p.locator('a.row[href^="/profile/person/"]').first().click(); await p.waitForURL(/person/); await p.locator('.person-form__footer button').waitFor(); }],
  ['Help row', '/profile', p => p.locator('.settings a[href^="/help"]')],
  ['Accent plum', '/profile', p => p.locator('#darstellung a[href*="accent=pflaume"]'), p => openSheet(p, 'darstellung')],
  ['Today for', '/', p => p.locator('.audience button.chip').last(), async p => { await p.locator('.audience__pill').click(); }],
  ['Add or scan', '/', p => p.locator('.scan-btn')],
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
  ['Open nutrition', '/recipe/yellow-kartoffelgratin', p => p.locator('.fact-strip [popovertarget=nutrition-sheet]')],
  ['Why sheet', '/recipe/yellow-kartoffelgratin', p => p.locator('button[popovertarget="why-sheet"]:visible').first()],
  ['Share guide', '/import', p => p.locator('a[href="/guide/share"]')],
  ['Own recipe', '/import', p => p.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type=submit]')],
  // Only a draft with something typed is listed; saving it with a wrong number keeps it open.
  ['Open draft', '/import', p => p.locator('.open-draft__link').first(), async p => {
    await p.locator('form:has(input[name="_handler"][value="own-recipe"]) button[type=submit]').click();
    await p.fill('input[name="Form.Title"]', 'Haferbrei');
    await p.fill('input[name="Form.Total"]', '9999');
    await p.locator('button[name="Form.Action"][value="save"]').click();
    await p.locator('.notice--error').waitFor();
    await p.goto(base + '/import');
  }],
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
  // The market in the list's top line: unfold it, go there by tile, end the trip.
  ['Unfold market', '/shopping', p => p.locator('.trip-market__fold > summary')],
  ['Go to market', '/shopping', p => p.locator('.market-tiles button[name=step]').first(), p => p.locator('.trip-market__fold > summary').click()],
  ['End trip', '/shopping', p => p.locator('form[data-trip-end] button'), p => p.locator('.trip-market__fold > summary').click()],
  // Cooking mode: open it, page forward, tick off, start a timer (all without a reload).
  ['Cooking mode', '/recipe/yellow-kartoffelgratin', p => p.getByRole('group', { name: 'Aktionen' }).getByRole('link', { name: 'Kochen' })],
  ['Cook tick off', '/recipe/yellow-kartoffelgratin/cook', p => p.locator('.cook-step.is-current [data-cook-check]').first()],
  ['Cook next', '/recipe/yellow-kartoffelgratin/cook', p => p.locator('.cook-step.is-current a.btn--primary')],
  ['Cook timer', '/recipe/yellow-kartoffelgratin/cook#schritt-6', p => p.locator('.cook-step.is-current .timer-chip')],
  ['Clear list', '/shopping', p => p.locator('form[action="/shopping/clear"] button'), p => p.locator('summary', { hasText: 'Liste leeren' }).click()],
  // A missed dish: the offer on a red recipe, what was missing, the next version, and back.
  ['Draft version', '/recipe/red-shakshuka', p => p.locator('form[data-comeback-offer] button[type=submit]')],
  ['Missing chip', '/', p => p.locator('form[data-comeback-ask] label.chip').first(), openMissedDish],
  ['Next version', '/', p => p.locator('form[data-comeback-ask] button[value="next"]'), openMissedDish],
  ['Bring back', '/', p => p.locator('.comeback-versions button').first(), async p => {
    await openMissedDish(p);
    if (await p.locator('.comeback-versions').count()) return;
    await p.locator('form[data-comeback-ask] button[value="next"]').click();
    await p.waitForURL(/\/import\/draft\//, { timeout: 30000 });
    await p.fill('input[name="Form.Title"]', 'Moussaka mit Karotte');
    await p.locator('button[name="Form.Action"][value="save"]').click();
    await p.waitForURL(/\/recipe\//, { timeout: 30000 });
    await openMissedDish(p);
  }],
  ['Tastes like before', '/', p => p.locator('form[data-comeback-ask] button[value="like-before"]'), openMissedDish],
  // Menu to print: another look and the verdict switch keep the page in place. A look can move the
  // text inside the preview (photo or drawing): a small cls there is that layout, not a flicker.
  ['Plan dish', '/recipe/yellow-kartoffelgratin', p => p.locator('form[action="/week/plan"] button[type=submit]'), p => p.locator('.section-dock [data-tour="plan"]').click()],
  ['Evening sentence', '/week', p => p.locator('#evening-ask .diary-sentence button[type=submit]'), async p => { await openSheet(p, 'plan-more'); await openSheet(p, 'evening-ask'); await p.fill('#evening-ask input[name="Sentence"]', 'Am 14. Geburtstag mit 6 Gästen'); }],
  ['Menu design', '/week/menu', p => p.locator('.menu-designs__item', { hasText: 'Sommer' })],
  ['Menu verdicts', '/week/menu', p => p.locator('input[name="tolerance"][role="switch"]'), p => p.locator('#menu-adjust .fold__summary').click()],
  ['Menu sentence', '/week/menu', p => p.locator('.menu-own__form > button[type=submit]'), p => p.fill('#menu-own-text', 'Herbst')],
  // Groups need two people, and the first-visit setup above needs exactly one, so these come
  // last: add a second person, add a group with both, then open and save it from the overview.
  ['Add person', '/profile/person/new', p => p.locator('[data-no-restrictions] button'), async p => { await p.fill('#name', 'Robin'); await p.click('.person-form__footer button'); }],
  ['Add group', '/profile/group/new', p => p.locator('form[action="/groups/save"] .person-form__footer button'), async p => {
    await p.fill('#group-name', 'Abendessen');
    for (const member of await p.locator('input[name="member"]').all()) await member.check();
  }],
  // The first group becomes the household itself: "Bearbeiten" next to it on the settings page.
  ['Open group', '/profile', p => p.locator('a[href^="/profile/group/g-"]').first()],
  ['Save group', '/profile', p => p.locator('form[action="/groups/save"] .person-form__footer button'), async p => {
    await p.locator('a[href^="/profile/group/g-"]').first().click();
    await p.waitForURL(/group/);
    await p.locator('.person-form__footer button').first().waitFor();
  }],
];

(async () => {
  const browser = await chromium.launch();
  let bad = 0;
  for (const [name, start, target, prepare] of paths) {
    const page = await browser.newPage({ viewport: { width: 390, height: 844 }, locale: 'de-DE' });
    page.setDefaultTimeout(8000);
    await page.addInitScript(onPurpose => {
      window.__cls = 0;
      window.__moved = new Set();
      const name = n => (n.nodeType === 1 ? n : n.parentElement);
      new PerformanceObserver(list => {
        for (const e of list.getEntries()) {
          if (e.hadRecentInput) continue;
          if (e.sources.length > 0 && e.sources.every(({ node }) => node && name(node)?.closest(onPurpose))) continue;
          window.__cls += e.value;
          for (const { node, previousRect: a, currentRect: b } of e.sources) {
            const el = node && name(node);
            if (el) window.__moved.add(`${el.tagName.toLowerCase()}.${el.classList[0] ?? el.id} ${Math.round(a.y)}->${Math.round(b.y)}`);
          }
        }
      }).observe({ type: 'layout-shift', buffered: true });
    }, movesOnPurpose);
    try {
      await page.goto(base + start);
      await page.waitForLoadState('networkidle');
      if (prepare) {
        await prepare(page);
        // A field filled by the script is no tap to the browser: what it unfolds would count here.
        await page.waitForTimeout(200);
        await page.evaluate(() => { window.__cls = 0; window.__moved.clear(); }); // measure the flow, not its setup
      }
      const el = target(page);
      if (await el.count() === 0) { bad++; console.log(`${name.padEnd(20)} MISSING element`); continue; }
      await el.scrollIntoViewIfNeeded();
      await page.evaluate(() => { window.__marker = 1; });
      const before = await page.evaluate(() => scrollY);
      await el.click();
      await page.waitForTimeout(1200);
      await page.waitForLoadState('networkidle');
      const r = await page.evaluate(() => ({
        reload: window.__marker !== 1, y: scrollY, cls: +window.__cls.toFixed(3), moved: [...window.__moved].join(', '), url: location.pathname + location.search,
      }));
      if (r.reload || r.cls > 0) bad++;
      console.log(`${name.padEnd(20)} fullReload=${r.reload} scroll ${before}->${r.y} cls=${r.cls} ${r.url}${r.cls > 0 ? `\n  moved: ${r.moved}` : ''}`);
    } catch (e) {
      bad++;
      console.log(`${name.padEnd(20)} ERROR ${e.message.split('\n')[0]}`);
    } finally {
      await page.close();
    }
  }
  await browser.close();
  console.log(bad ? `${bad} path(s) with reload, layout shift, missing element or error` : 'All paths calm');
  process.exit(bad ? 1 : 0);
})();
