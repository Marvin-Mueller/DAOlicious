import { test, expect, expectNoHorizontalScroll, afterPost, afterInstant, savePerson, openPersonSheet, openExtra } from './fixtures';

// Core flows. Selectors use URLs and structure rather than wording, so text and
// translation changes do not break them. When a flow changes on purpose, adjust
// the test in the same PR.

test('Health', async ({ request }) => {
  const res = await request.get('/healthz');
  expect(res.status()).toBe(200);
  expect(await res.text()).toBe('Healthy');
});

test('Start page shows tolerable recipes, red ones only under "All"', async ({ page }) => {
  await page.goto('/recipes');
  const rows = page.locator('a[href^="/recipe/"]');
  await expect(rows.first()).toBeVisible();
  await expect(page.locator('a[href="/recipe/red-shakshuka"]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);

  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  await page.locator('#filter-sheet label.segmented__item', { hasText: 'Alle' }).click();
  await page.locator('#filter-sheet [data-filter-apply]').click();
  await expect(page).toHaveURL(/showRed=true/);
  await expect(page.locator('a[href="/recipe/red-shakshuka"]').first()).toBeVisible();
});

test('Recipe shows verdict and reasoning', async ({ page }) => {
  await page.goto('/recipes?showRed=true');
  await page.locator('a[href="/recipe/red-shakshuka"]').first().click();
  await expect(page).toHaveURL(/\/recipe\/red-shakshuka$/);
  await expect(page.locator('h1')).toContainText(/shakshuka/i);
  // Transparency rule (CLAUDE.md): every verdict carries its reasons.
  await expect(page.locator('.verdict-panel')).toBeVisible();
  // The hidden share text also names the ingredient; check the visible reasons only.
  await expect(page.getByText(/tomate/i).filter({ visible: true }).first()).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Unknown recipe shows a friendly page instead of an error', async ({ page }) => {
  await page.goto('/recipe/does-not-exist');
  // A way home: the back button (on the phone it takes the logo's place in the top bar).
  await expect(page.locator('a.back-link[href="/recipes"]')).toBeVisible();
});

test('Settings: a person opens on their own page, saving goes back to the overview', async ({ page }) => {
  await page.goto('/profile');
  await page.locator('a.row[href^="/profile/person/"]').first().click();
  await expect(page).toHaveURL(/\/profile\/person\//);
  await expectNoHorizontalScroll(page);
  const save = page.locator('form[action="/profile/save"] .person-form__footer button');
  await save.click();
  await expect(page).toHaveURL(/\/profile\?saved=1/);
});

test('Settings: "Mag nicht" turns typed words into chips', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'taste');
  const input = page.locator('#dislikes-input');
  await input.fill('Oliven');
  await input.press('Enter');
  await expect(page).toHaveURL(/\/profile\/person\/new/);
  const chip = page.locator('.chip-input__chip', { hasText: 'Oliven' });
  await expect(chip).toBeVisible();
  await expect(input).toHaveValue('');
  await chip.click();
  await expect(chip).toHaveCount(0);
});

test('Settings: own tolerance is entered as chips and saved', async ({ page }, info) => {
  const name = `Chips ${info.project.name}`;
  await page.goto('/profile/person/new');
  await page.fill('#name', name);
  await openPersonSheet(page, 'own');
  const tolerated = page.locator('#tolerated-input');
  await tolerated.fill('Tomate, Spinat');
  await tolerated.press('Enter');
  await expect(page.locator('[data-chip-input]:has(#tolerated-input) .chip-input__chip')).toHaveCount(2);
  const notTolerated = page.locator('#notTolerated-input');
  await notTolerated.fill('Knoblauch');
  await notTolerated.press('Enter');
  const garlic = page.locator('.chip-input__chip', { hasText: 'Knoblauch' });
  await expect(garlic).toBeVisible();
  await expect(notTolerated).toHaveValue('');
  await page.locator('.chip-input__chip', { hasText: 'Spinat' }).click();
  await expect(page.locator('.chip-input__chip', { hasText: 'Spinat' })).toHaveCount(0);
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?saved=1/);
  await page.locator('a.row', { hasText: name }).first().click();
  await expect(page.locator('[data-chip-input]:has(#tolerated-input) .chip-input__chip')).toHaveText(['Tomate']);
  await expect(page.locator('[data-chip-input]:has(#notTolerated-input) .chip-input__chip')).toHaveText(['Knoblauch']);
  // Leave the shared demo household as it was.
  await page.locator('.person-form__danger button').click();
  await expect(page).toHaveURL(/\/profile\?deleted=1/);
});

test('Search finds recipes despite typos, without reloading', async ({ page }) => {
  await page.goto('/recipes?showRed=true');
  await page.evaluate(() => ((window as unknown as { marker: number }).marker = 1));
  const search = page.locator('form[data-filter-form] input[name="q"]');
  await search.click();
  await search.pressSequentially('kartofel', { delay: 40 });
  await expect(page).toHaveURL(/q=kartofel/);
  // Results only: the "Today" card may name a dish other specs planned for today.
  const result = (href: string) => page.locator(`a[href="${href}"]:not(.today-card__meal)`);
  await expect(result('/recipe/yellow-kartoffelgratin')).toBeVisible();
  await expect(result('/recipe/red-shakshuka')).toHaveCount(0);
  await expect(search).toBeFocused();
  await expect(search).toHaveValue('kartofel');
  expect(await page.evaluate(() => (window as unknown as { marker?: number }).marker)).toBe(1);
  await expectNoHorizontalScroll(page);
});

test('Diet filter hides meat', async ({ page }) => {
  await page.goto('/recipes?showRed=true');
  await page.locator('button[popovertarget="filter-sheet"]').first().click();
  await page.locator('#filter-sheet label.chip', { hasText: 'Vegetarisch' }).click();
  await page.locator('#filter-sheet button[type="submit"]').click();

  await expect(page).toHaveURL(/diet=vegetarisch/);
  await expect(page.locator('a[href="/recipe/red-shakshuka"]')).toBeVisible();
  await expect(page.locator('a[href="/recipe/green-haehnchen-reis"]')).toHaveCount(0);
  await page.goto('/recipes?showRed=true&diet=vegan');
  await expect(page.locator('a[href="/recipe/red-shakshuka"]')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('Mark favorite and filter', async ({ page }, testInfo) => {
  // Phone and desktop run at the same time against one app: each marks its own recipe.
  const id = testInfo.project.name === 'handy' ? 'yellow-pasta-cremefraiche' : 'green-haehnchen-reis';
  const heart = page.locator('form[action="/recipes/favorite"] button');
  await page.goto(`/recipe/${id}`);
  await afterInstant(page, () => heart.click());
  await expect(heart).toHaveAttribute('aria-pressed', 'true');

  await page.goto('/recipes?favorites=1');
  await expect(page.locator(`a[href="/recipe/${id}"]`)).toBeVisible();
  await expect(page.locator('a[href="/recipe/yellow-kartoffelgratin"]')).toHaveCount(0);

  await page.goto(`/recipe/${id}`);
  await afterInstant(page, () => heart.click());
  await expect(heart).toHaveAttribute('aria-pressed', 'false');
});
test('Assign own category and filter by it', async ({ page }, testInfo) => {
  const [id, word] = testInfo.project.name === 'handy'
    ? ['yellow-kartoffelgratin', 'Sonntag']
    : ['red-shakshuka', 'Brunch am See'];
  await page.goto(`/recipe/${id}`);
  await openExtra(page, '.recipe__categories');
  await page.locator('.recipe-tags__list button[popovertarget="tags-sheet"]').click();
  await page.locator('#tags-own').fill(word);
  await page.locator('#tags-sheet button[type="submit"]:not([name])').click();

  const chip = page.locator('.recipe-tags__list a', { hasText: word });
  await expect(chip).toBeVisible();
  await chip.click();
  await expect(page).toHaveURL(/category=/);
  await page.goto(`/recipes?showRed=true&category=${encodeURIComponent(word)}`);
  await expect(page.locator('.recipe-list .row__title')).toHaveCount(1);
  await expect(page.locator(`a[href="/recipe/${id}"]`)).toBeVisible();

  await page.goto(`/recipe/${id}`);
  await openExtra(page, '.recipe__categories');
  await page.locator('.recipe-tags__list button[popovertarget="tags-sheet"]').click();
  await page.locator('#tags-sheet button[name="reset"]').click();
  await expect(page.locator('.recipe-tags__list a', { hasText: word })).toHaveCount(0);
});
test('Write a note and search for it', async ({ page }, testInfo) => {
  const [id, word] = testInfo.project.name === 'handy'
    ? ['yellow-pasta-cremefraiche', 'Zitronenabrieb']
    : ['green-haehnchen-reis', 'Ingwerscheiben'];
  await page.goto(`/recipe/${id}`);
  // No note yet: no note section, "Add a note" waits behind ⋯.
  await expect(page.locator('#notiz')).toHaveCount(0);
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator('#recipe-more button[popovertarget="note-sheet"]').click();
  await expect(page.locator('#recipe-more')).toBeHidden();
  await page.locator('#note-text').fill(`Mit ${word}`);
  await page.locator('#note-sheet button[type="submit"]:not([name])').click();
  await openExtra(page, '.recipe-note');
  await expect(page.locator('.recipe-note__text')).toContainText(word);

  await page.goto(`/recipes?q=${word}`);
  await expect(page.locator('.recipe-list .row__title')).toHaveCount(1);
  await expect(page.locator(`a[href="/recipe/${id}"]`)).toBeVisible();

  await page.goto(`/recipe/${id}`);
  await openExtra(page, '.recipe-note');
  await page.locator('#notiz [popovertarget="note-sheet"]').first().click();
  await page.locator('#note-sheet button[name="delete"]').click();
  await expect(page.locator('#notiz')).toHaveCount(0);
});
test('Upload own photo (shrunk in the browser) and remove it', async ({ page }, testInfo) => {
  const id = testInfo.project.name === 'handy' ? 'yellow-kartoffelgratin' : 'red-shakshuka';
  await page.goto(`/recipe/${id}`);
  // A 2400 px wide PNG: the page shrinks it to a JPEG of at most 1600 px before sending.
  const png = await page.evaluate(async () => {
    const canvas = Object.assign(document.createElement('canvas'), { width: 2400, height: 1600 });
    canvas.getContext('2d').fillRect(0, 0, 2400, 1600);
    const blob = await new Promise(r => canvas.toBlob(r, 'image/png'));
    return Array.from(new Uint8Array(await blob.arrayBuffer()));
  });
  // "⋯" → "Foto hinzufügen" opens the add sheet; the photo is sent as soon as it is chosen.
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator('#recipe-more [popovertarget="photo-add"]').click();
  await page.locator('#photo-add input[type="file"]').setInputFiles({ name: 'large.png', mimeType: 'image/png', buffer: Buffer.from(png) });

  // The demo recipe has no picture of its own source, so the photo becomes the recipe picture.
  const photo = page.locator('.recipe-hero__open img');
  await expect(photo).toHaveCount(1);
  await expect(photo).toHaveAttribute('src', /\/recipes\/photo\/[0-9a-f]{32}\.jpg$/);
  // Wait until the image has loaded before removing it: otherwise its request can
  // arrive after the file is gone and log a 404 console error (CI flake on desktop).
  await expect.poll(() => photo.evaluate(img => (img as HTMLImageElement).complete ? (img as HTMLImageElement).naturalWidth : 0)).toBeGreaterThan(0);
  expect(await photo.evaluate(img => (img as HTMLImageElement).naturalWidth)).toBeLessThanOrEqual(1600);

  // The hero opens the viewer; removing lives in its bar.
  await photo.click();
  const viewer = page.locator('#photo-viewer');
  await expect(viewer).toBeVisible();
  await viewer.locator('.viewer__remove').first().click();
  await expect(photo).toHaveCount(0);
});
test('Delete recipe and undo', async ({ page }, testInfo) => {
  const id = testInfo.project.name === 'handy' ? 'yellow-pasta-cremefraiche' : 'green-haehnchen-reis';
  await page.goto(`/recipe/${id}`);
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator('#recipe-more form[action="/recipes/delete"] button').click();

  await expect(page).toHaveURL(/deleted=/);
  await expect(page.locator(`a[href="/recipe/${id}"]`)).toHaveCount(0);
  await page.locator('.notice--undo button').click();

  await expect(page).toHaveURL(new RegExp(`/recipe/${id}$`));
  await page.goto('/recipes');
  await expect(page.locator(`a[href="/recipe/${id}"]`)).toBeVisible();
});

test('Edit recipe and re-score', { tag: '@ingest' }, async ({ page }, testInfo) => {
  // Title and times only. A demo recipe counts as one from elsewhere, so the edit becomes our
  // version and the test deletes it again at the end. Saving re-scores with the
  // ingest's heuristics instead of the seed's hand-set roles (on the Shakshuka the tomato stopped
  // being load-bearing, plain-language then saw Yellow), and our version replaces the switch the
  // adapted-recipe spec reads on the gratin. So it runs once, on the phone, on the potato mash:
  // no other spec of the shared household reads its roles, verdict or switch.
  test.skip(testInfo.project.name !== 'handy', 'one run edits the shared demo recipe');
  const id = 'yellow-kartoffelstock';
  await page.goto(`/recipe/${id}`);
  const before = await page.locator('h1').innerText();
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator(`#recipe-more a[href="/recipe/${id}/edit"]`).click();

  const title = page.locator('input[name="Form.Title"]');
  const changed = `${await title.inputValue()} (${testInfo.project.name})`;
  await title.fill(changed);
  await page.locator('input[name="Form.Prep"]').fill('12');
  await expectNoHorizontalScroll(page);
  await page.locator('form .btn--primary').click();

  await expect(page).toHaveURL(new RegExp(`/recipe/${id}$`), { timeout: 20_000 });
  await expect(page.locator('h1')).toHaveText(changed);

  await page.locator('button[data-tour="recipe-more"]').click();
  const remove = page.locator('#recipe-more details.recipe__own-delete');
  await remove.locator('summary').click();
  await afterPost(page, () => remove.getByRole('button', { name: 'Ja, unsere Fassung löschen' }).click());
  await expect(page.locator('h1')).toHaveText(before);
});

test('First visit: setup, no other card, and the tour waits in the help', async ({ page }) => {
  await page.goto('/');
  // The first-visit setup follows while nobody has named the built-in person yet (other
  // tests on the same app may have added people already, then it is skipped).
  const setup = page.locator('.setup-hint');
  if (await setup.count()) {
    await setup.locator('a[href^="/setup/later"]').click();
    await expect(setup).toHaveCount(0);
  } else {
    // Put off all the same: the card comes up as soon as those tests have deleted their people.
    await page.goto('/setup/later?returnUrl=/');
  }
  await expect(page.locator('.news-hint')).toHaveCount(0);
  await expect(page.locator('a[href*="tour"]')).toHaveCount(0);

  await page.goto('/help');
  await page.locator('#rundgaenge .fold__summary').click();
  await page.locator('#rundgaenge a[href="/?tour=start"]').click();
  const tip = page.locator('.tour-tip');
  await expect(tip).toBeVisible();
  const counter = tip.locator('.tour-tip__count');
  for (let i = 1; i < 5; i++) {
    await expect(counter).toHaveText(`${i} von 5`);
    // From a scrolled list back to the start page: the settings button had left with the title.
    if (i === 4) await page.evaluate(() => window.scrollTo(0, 600));
    await tip.locator('.btn--primary').click();
  }
  await expect(counter).toHaveText('5 von 5');
  await expect(page.locator('.topbar__me')).toBeVisible();
  await tip.locator('.btn--primary').click();
  await expect(tip).toHaveCount(0);
  await page.goto('/');
  await expect(page.locator('.news-hint')).toHaveCount(0);
  await expectNoHorizontalScroll(page);
});

test('News: chained tours continue across pages and are remembered', async ({ page, context }) => {
  // What "Show me" in the news hint links to: the shopping list tour, then "Today for" on /.
  await page.goto('/shopping?tour=einkauf,heute-fuer&new=1');
  const tip = page.locator('.tour-tip');
  await expect(tip).toBeVisible();
  const counter = tip.locator('.tour-tip__count');
  const total = (await counter.textContent())?.match(/\d+/g)?.[1];
  let sawStart = false;
  for (let i = 0; i < 12 && (await tip.count()) > 0; i++) {
    const [step, of] = (await counter.textContent())?.match(/\d+/g) ?? [];
    expect(of).toBe(total); // the count stays the same across pages
    await tip.locator('.btn--primary').click();
    if (step === of) break;
    await expect(counter).not.toHaveText(new RegExp(`^${step}\\D`));
    sawStart ||= new URL(page.url()).pathname === '/';
  }
  expect(sawStart).toBe(true);
  await expect(tip).toHaveCount(0);
  const done = (await context.cookies()).find(c => c.name === 'dao-tours')?.value.split('.') ?? [];
  expect(done).toEqual(expect.arrayContaining(['einkauf', 'heute-fuer']));
});

test('Tours: doing what a step says on the same page keeps the tour', async ({ page }) => {
  await page.goto('/?tour=heute-fuer');
  const tip = page.locator('.tour-tip');
  await expect(tip).toBeVisible();
  const first = await tip.locator('.tour-tip__title').textContent();
  await tip.locator('.btn--primary').click();
  await expect(tip.locator('.tour-tip__title')).not.toHaveText(first ?? '');
  const title = await tip.locator('.tour-tip__title').textContent();
  // Tap a "Today for" chip like the step suggests: an enhanced form post back to /.
  const loaded = page.evaluate(() => new Promise<void>(resolve => {
    const blazor = (window as unknown as { Blazor: { addEventListener(n: string, h: () => void): void; removeEventListener(n: string, h: () => void): void } }).Blazor;
    const done = () => { blazor.removeEventListener('enhancedload', done); resolve(); };
    blazor.addEventListener('enhancedload', done);
  }));
  await page.locator('form.audience__form').first().evaluate(form => {
    const button = form.querySelector<HTMLButtonElement>('button[type="submit"]:not([disabled])');
    (form as HTMLFormElement).requestSubmit(button);
  });
  await loaded;
  await expect(tip).toBeVisible();
  await expect(tip.locator('.tour-tip__title')).toHaveText(title ?? '');
  // A full reload is not a step's action: the tour ends quietly.
  await page.reload();
  await expect(page.locator('.audience__pill').first()).toBeVisible();
  await expect(tip).toHaveCount(0);
});

test('Sending feedback stays on the help page and confirms', async ({ page }) => {
  await page.goto('/help');
  await page.getByRole('heading', { name: 'Feedback' }).click();
  const form = page.locator('form[action="/feedback"]');
  await form.locator('textarea[name="text"]').fill('E2E: share button missing');
  await form.locator('button[type=submit]').click();
  await expect(page).toHaveURL(/\/help\?feedback=1/);
  await expect(page.locator('.notice[role="status"]', { hasText: 'Danke' })).toBeVisible();
  await expectNoHorizontalScroll(page);
});
