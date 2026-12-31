import type { Page } from '@playwright/test';
import { test, expect, afterPost, expectNoHorizontalScroll } from './fixtures';
import { withClipboard, withLinkPreview } from './clipboard';

// The round button leads to the page that takes anything (ScanPage.razor), a shared link to its
// recipe form (Import.razor, ADR 0095). This
// household has no photo and text reading: links and own recipes only, so the field shows at once.

const link = 'https://www.chefkoch.de/rezepte/1/kuerbissuppe.html';
const preview = '[data-scan-preview]';

test('Add recipe: a copied link shows its recipe first, and only then the button to add it', async ({ page }) => {
  await withClipboard(page, `Schau mal: ${link}!`);
  const asked = await withLinkPreview(page, { title: 'Kürbissuppe', facts: '9 Zutaten · 40 Min.' });
  await page.goto('/');
  await page.getByRole('link', { name: 'Hinzufügen oder scannen' }).click();
  await expect(page).toHaveURL(/\/scan$/);
  await expect(page.getByRole('button', { name: 'Hinzufügen', exact: true })).toHaveCount(0);

  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Kürbissuppe' })).toBeVisible();
  await expect(page.locator(preview)).toContainText('chefkoch.de');
  await expect(page.locator(preview)).toContainText('9 Zutaten · 40 Min.');
  await expect(page.locator(preview).getByRole('button', { name: 'Hinzufügen' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Selbst schreiben' })).toBeHidden();
  expect(asked).toHaveLength(1);
  expect(asked[0]).toContain(link);
  expect(asked[0]).not.toContain(`${link}!`);

  await page.getByRole('button', { name: 'Etwas anderes' }).click();
  await expect(page.locator(preview)).toBeHidden();
  await expect(page.getByRole('button', { name: 'Selbst schreiben' })).toBeVisible();
});

test('Add recipe: a page without a recipe says so and cannot be added', async ({ page }) => {
  await withClipboard(page, 'https://example.org/impressum');
  await withLinkPreview(page, { refusal: 'Auf dieser Seite haben wir kein Rezept gefunden.' });
  await page.goto('/import');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await expect(page.locator(preview)).toContainText('kein Rezept gefunden');
  await expect(page.locator(preview).getByRole('button', { name: 'Hinzufügen' })).toBeHidden();
});

test('Add recipe: without a connection the button can be tapped again', async ({ page, context }) => {
  await withClipboard(page, link);
  await withLinkPreview(page, { title: 'Kürbissuppe' });
  await page.goto('/import');
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  const add = page.locator(preview).getByRole('button', { name: 'Hinzufügen' });
  await context.setOffline(true);
  await add.click();
  await expect(page.locator('.notice--client')).toBeVisible();
  await expect(add).not.toHaveAttribute('aria-busy', 'true');
  // Tapped again, it is sent again.
  await page.evaluate(() => {
    document.addEventListener('submit', () => { document.body.dataset.sent = 'again'; }, { capture: true, once: true });
  });
  await add.click();
  await expect(page.locator('body')).toHaveAttribute('data-sent', 'again');
  await context.setOffline(false);
});

test('Add recipe: an import lost in a restart closes no ring as if it was added', async ({ page }) => {
  await page.route('**/shopping', async route => {
    const answer = await route.fetch();
    await route.fulfill({ response: answer, body: (await answer.text()).replace('class="scan-btn"', 'class="scan-btn" data-import="adding"') });
  });
  await page.goto('/shopping');
  await page.evaluate(() => {
    const button = document.querySelector('.scan-btn[data-import="adding"]') as HTMLElement;
    new MutationObserver(() => {
      if (button.classList.contains('scan-btn--done')) document.body.dataset.closed = 'yes';
    }).observe(button, { attributes: true });
  });
  // The next question answers with the plain button and no message.
  await expect(page.locator('.scan-btn')).not.toHaveAttribute('data-import', 'adding', { timeout: 10_000 });
  await expect(page.locator('body')).not.toHaveAttribute('data-closed', 'yes');
});

test('Add recipe: where the browser allows it, a copied recipe shows without a tap', async ({ page }) => {
  await withClipboard(page, link, true);
  await withLinkPreview(page, { title: 'Kürbissuppe' });
  await page.goto('/import');
  await expect(page.getByRole('heading', { name: 'Kürbissuppe' })).toBeVisible();
  // Put away once, it is not offered again.
  await page.getByRole('button', { name: 'Etwas anderes' }).click();
  await page.evaluate(() => window.dispatchEvent(new Event('focus')));
  await expect(page.locator(preview)).toBeHidden();
});

test('Add recipe: anything else in the clipboard is left alone', async ({ page }) => {
  await withClipboard(page, 'https://bank.example/konto?token=geheim', true);
  const asked = await withLinkPreview(page, {});
  await page.goto('/import');
  await expect(page.getByRole('button', { name: 'Einfügen', exact: true })).toBeVisible();
  await expect(page.locator(preview)).toBeHidden();
  expect(asked).toHaveLength(0);
});

test('Add recipe: a shared link shows its recipe at once', async ({ page }) => {
  await withLinkPreview(page, { title: 'Kürbissuppe' });
  await page.goto(`/import?url=${encodeURIComponent(link)}`);
  await expect(page.getByRole('heading', { name: 'Kürbissuppe' })).toBeVisible();
  await page.getByRole('button', { name: 'Etwas anderes' }).click();
  await expect(page.getByLabel('Link oder Text')).toHaveValue(link);
});

test('Add recipe: the page holds on a small phone with very large text', async ({ page, context, baseURL }) => {
  await withClipboard(page, link);
  await withLinkPreview(page, { title: 'Kürbiscremesuppe mit Süsskartoffelwürfelchen', facts: '9 Zutaten · 40 Min.' });
  await page.setViewportSize({ width: 320, height: 700 });
  await context.addCookies([{ name: 'dao-text', value: 'sehr-gross', url: baseURL ?? '' }]);
  await page.goto('/import');
  await expectNoHorizontalScroll(page);
  await page.getByRole('button', { name: 'Einfügen', exact: true }).click();
  await expect(page.locator(preview)).toBeVisible();
  await expectNoHorizontalScroll(page);
});

test('Add recipe: nothing moves under the finger when the recipe behind a link arrives', async ({ page }) => {
  let answer = () => {};
  const held = new Promise<void>(resolve => { answer = resolve; });
  const image = `data:image/svg+xml,${encodeURIComponent('<svg xmlns="http://www.w3.org/2000/svg" width="4" height="3"/>')}`;
  await page.route('**/import/preview', async route => {
    await held;
    await route.fulfill({ json: { title: 'Kürbissuppe', facts: '9 Zutaten', image } });
  });
  await page.goto(`/import?url=${encodeURIComponent(link)}`);
  const card = page.locator(preview);
  // The address says the site once.
  await expect(card.getByRole('heading')).toHaveText('rezepte/1/kuerbissuppe.html');
  const add = card.getByRole('button', { name: 'Hinzufügen' });
  const before = await add.boundingBox();
  answer();
  await expect(card.locator('img')).toBeVisible();
  const after = await add.boundingBox();
  expect(Math.abs((after?.y ?? 0) - (before?.y ?? 0))).toBeLessThan(4);
});

// The sample on /design with its check about to end; what *verdict* says arrives with end().
const formingRecipe = async (page: Page, verdict: { tone: string; label: string }, foods: object[] | null) => {
  // A running import whose recipe page never comes.
  let shown = false;
  await page.route('**/design', async route => {
    if (shown) return;
    shown = true;
    const answer = await route.fetch();
    await route.fulfill({ response: answer, body: (await answer.text()).replace('<div class="forming">', '<div data-forming-job="sample"><div class="forming">') });
  });
  let end = () => {};
  const checked = new Promise<void>(resolve => { end = resolve; });
  await page.route('**/import/activity/sample', async route => {
    await checked;
    await route.fulfill({ json: { stage: 'Succeeded-7', done: true, verdict: { ...verdict, foods } } });
  });
  await page.goto('/design');
  const forming = page.locator('[data-forming-job]');
  const light = forming.locator('[data-forming-verdict]');
  await expect(forming.locator('.forming__food')).toHaveText(['Kürbis', 'Apfel', 'Zwiebel', 'Kürbiskernöl']);
  await expect(light).toHaveClass(/forming__fact--checking/);
  await expect(light).not.toHaveClass(/verdict--/);
  return { forming, light, end };
};

test('Add recipe: the check runs over the foods, and the verdict lights up last', async ({ page }) => {
  const foods = [{ line: '1 Zwiebel', tone: 'warn', swap: 'Fenchel', icon: 'fennel' }, { line: '1 Apfel', tone: 'stop' }];
  const { forming, light: verdict, end } = await formingRecipe(page, { tone: 'warn', label: 'Mit Anpassung' }, foods);
  end();
  await expect(verdict).toHaveText('Mit Anpassung');
  await expect(verdict).toHaveClass(/verdict--warn/);
  await expect(forming.locator('.forming__food')).toHaveText(['Kürbis', 'Apfel Passt nicht', 'Fenchel Mit Anpassung', 'Kürbiskernöl']);
  await expect(forming.locator('.forming__food--stop')).toHaveText('Apfel Passt nicht');
  await expect(forming.locator('.forming__food--warn use')).toHaveAttribute('href', /#fennel$/);
});

test('Add recipe: on a recipe that fits the check passes every food', async ({ page }) => {
  const fits = await formingRecipe(page, { tone: 'ok', label: 'Passt' }, []);
  fits.end();
  await expect(fits.light).toHaveText('Passt');
  await expect(fits.forming.locator('.forming__food--checked')).toHaveCount(4);
  await expect(fits.forming.locator('.forming__food--warn, .forming__food--stop')).toHaveCount(0);
});

test('Add recipe: an import that ends before its foods were shown still shows them and their check', async ({ page }) => {
  const { forming, light, end } = await formingRecipe(page, { tone: 'warn', label: 'Mit Anpassung' }, [{ line: '1 Apfel', tone: 'stop' }]);
  const read = await forming.locator('.forming').evaluate(el => el.outerHTML);
  await page.route('**/import/activity/sample/forming', route => route.fulfill({ contentType: 'text/html', body: read }));
  await forming.locator('.forming__foods').evaluate(el => el.replaceChildren());
  await expect(forming.locator('.forming__food')).toHaveCount(0);
  end();
  await expect(light).toHaveText('Mit Anpassung');
  await expect(forming.locator('.forming__food--checked')).toHaveCount(4);
  await expect(forming.locator('.forming__food--stop')).toHaveText('Apfel Passt nicht');
});

test('Add recipe: a flag without a line lets the check pass no food', async ({ page }) => {
  const lost = await formingRecipe(page, { tone: 'warn', label: 'Mit Anpassung' }, null);
  lost.end();
  await expect(lost.light).toHaveText('Mit Anpassung');
  await expect(lost.forming.locator('.forming__food--checked')).toHaveCount(0);
});

test('Add recipe: writing it yourself opens an empty draft', async ({ page }) => {
  await page.goto('/import');
  await afterPost(page, () => page.getByRole('button', { name: 'Selbst schreiben' }).click());
  await expect(page).toHaveURL(/\/import\/draft\//);
});

test('Import page: without reading, a post is not sent to a way that is missing', async ({ page }) => {
  await page.goto(`/import?url=${encodeURIComponent('https://www.instagram.com/reel/X/')}&problem=instagram`);
  await expect(page.locator('.notice--error')).toContainText('nicht eingerichtet');
  await expect(page.getByText('Foto oder Datei')).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Selbst schreiben' })).toBeVisible();
});
