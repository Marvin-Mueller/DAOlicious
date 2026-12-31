import type { Locator, Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, deleteDiaryEntry } from './fixtures';
import { schemes, seriousViolations } from './axe';
import { formPost } from './diary-person';

// The five core jobs of the app, timed in taps on the phone (quality audit, chapter 2):
// what can I cook today, why yellow, shop, cook, what didn't agree. Each job starts with a
// tap on its tab and counts every tap after it until the person sees the answer.
//
// Target: at most TARGET taps from the tab. A job that needs more today has its current count
// as its ceiling in CEILING: the ceiling may only go down (lower it when a change saves a tap,
// never raise it), so no change makes a core job longer without this spec failing.
// Selectors follow roles and URLs; the German names are the de-CH UI of the demo app.

const TARGET = 2;
const CEILING: Record<string, number> = {
  // Today → "Beschwerden" → pick what it was → "Eintragen".
  'what didn\'t agree': 3,
};

/** One job: taps its tab, then counts every further tap. */
class Job {
  taps = 0;
  constructor(private readonly page: Page, readonly name: string) {}

  /** Opens the app and taps the tab the job starts from (not counted). */
  async fromTab(href: string): Promise<void> {
    await this.page.goto('/');
    const tab = this.page.locator(`nav.tabbar a[href="${href}"]`);
    if (href !== '/') {
      await tab.click();
      await expect(this.page).toHaveURL(url => url.pathname === href);
    }
    await expect(tab).toHaveAttribute('aria-current', 'page');
  }

  async tap(target: Locator): Promise<void> {
    await target.click();
    this.taps++;
  }

  /** The answer is on screen: checks the count against the target or the job's ceiling. */
  done(): void {
    const limit = CEILING[this.name] ?? TARGET;
    expect(this.taps, `taps for "${this.name}" (target ${TARGET}, ceiling ${limit})`).toBeLessThanOrEqual(limit);
  }
}

test.beforeEach(({ isMobile }) => {
  test.skip(!isMobile, 'taps from the tab bar: the phone is where the jobs are timed');
});

test('Core job "what can I cook today": the recipes tab lists tolerable dishes with their verdict', async ({ page }) => {
  const job = new Job(page, 'what can I cook today');
  await job.fromTab('/recipes');
  const first = page.getByRole('list', { name: 'Rezeptliste' }).getByRole('link').first();
  await expect(first).toBeVisible();
  await expect(first).toContainText(/Passt|Mit Anpassung/);
  // Red dishes stay hidden by default (CLAUDE.md, central domain rule).
  await expect(page.locator('a[href="/recipe/red-shakshuka"]')).toHaveCount(0);
  job.done();
  await expectNoHorizontalScroll(page);
});

test('Core job "why yellow": a yellow dish names its reasons and the substitute', async ({ page }) => {
  const job = new Job(page, 'why yellow');
  await job.fromTab('/recipes');
  await job.tap(page.locator('a[href="/recipe/yellow-kartoffelgratin"]').first());
  await expect(page).toHaveURL(/\/recipe\/yellow-kartoffelgratin$/);
  // The verdict sentence names the ingredient; the line's "i" opens the explanation.
  const verdict = page.getByRole('region', { name: 'Bewertung' });
  await expect(verdict).toContainText('Mit Anpassung');
  await expect(verdict).toContainText('Rahm');
  await job.tap(page.getByRole('button', { name: 'Warum Rahm?' }).first());
  const why = page.locator('[popover]:popover-open');
  await expect(why).toBeVisible();
  await expect(why).toContainText(/Laktose/);
  job.done();
  await expectNoHorizontalScroll(page);
});

test('Core job "shop": a dish goes on the list as its substitutes', async ({ page }) => {
  const job = new Job(page, 'shop');
  const recipe = 'yellow-kartoffelgratin';
  try {
    await job.fromTab('/recipes');
    await job.tap(page.locator(`a[href="/recipe/${recipe}"]`).first());
    const list = page.getByRole('group', { name: 'Aktionen' }).getByRole('button', { name: /Auf die Liste|Liste aktualisieren/ });
    await job.tap(list);
    await expect(page.locator('.section-dock__list--done')).toBeVisible();
    job.done();

    // The shopping tab then shows the substitute, not the original.
    await page.goBack();
    await job.fromTab('/shopping');
    await expect(page.locator('main')).toContainText('Laktosefreier Rahm');
    await expectNoHorizontalScroll(page);
  } finally {
    await formPost(page)('/shopping/remove-recipe', { recipeId: recipe });
  }
});

test('Core job "allergy card": the start page has it one tap away', async ({ page }) => {
  const job = new Job(page, 'allergy card');
  await job.fromTab('/');
  await job.tap(page.locator('[data-tour="nav-eating-out"]'));
  await expect(page.locator('.allergy-card').first()).toBeVisible();
  job.done();
});

test('Core job "cook": cooking mode opens ready to start', async ({ page }) => {
  const job = new Job(page, 'cook');
  await job.fromTab('/recipes');
  await job.tap(page.locator('a[href="/recipe/yellow-kartoffelstock"]').first());
  await job.tap(page.getByRole('group', { name: 'Aktionen' }).getByRole('link', { name: 'Kochen' }));
  await expect(page).toHaveURL(/\/recipe\/yellow-kartoffelstock\/cook/);
  // The first screen gets everything ready: ingredients with their substitutes, then step 1.
  await expect(page.locator('#schritt-0.is-current')).toBeVisible();
  job.done();
  await expectNoHorizontalScroll(page);
});

test('Core job "what didn\'t agree": complaints land in the diary', async ({ page }) => {
  const job = new Job(page, 'what didn\'t agree');
  await page.goto('/diary');
  const entries = page.locator('.diary-item', { hasText: 'Blähungen' });
  const before = await entries.count();
  await job.fromTab('/');
  await job.tap(page.getByRole('button', { name: 'Mit Beschwerden', exact: true }));
  const sheet = page.locator('#diary-complaint');
  await expect(sheet).toBeVisible();
  await job.tap(sheet.locator('label.chip', { hasText: 'Blähungen' }));
  await job.tap(sheet.getByRole('button', { name: 'Eintragen' }));
  // The answer stays on the start page, marked; the diary has the entry.
  await expect(page.getByRole('button', { name: 'Mit Beschwerden', exact: true })).toHaveAttribute('aria-pressed', 'true');
  await expect(sheet).toBeHidden();
  expect(new URL(page.url()).pathname).toBe('/');
  job.done();
  await page.goto('/diary');
  await expect(entries).toHaveCount(before + 1);
  await expectNoHorizontalScroll(page);
  // Leave the shared demo diary as it was.
  await deleteDiaryEntry(entries.first());
  await expect(entries).toHaveCount(before);
});

test('The idea of the day on the start page opens its dish', async ({ page }) => {
  await page.goto('/');
  const idea = page.locator('[data-tour="today-idea"] a.row');
  const name = (await idea.locator('.row__title').innerText()).trim();
  await idea.click();
  await expect(page).toHaveURL(/\/recipe\/[^/]+$/);
  await expect(page.locator('.recipe__title')).toHaveText(name);
});

// The start page has it only on days when the journey's dish suits, so its sample in the catalogue stands in.
test('The idea from the culinary journey is accessible and opens its dish', async ({ page }) => {
  await page.goto('/design');
  const idea = page.locator('section[aria-labelledby="ds-idea"]');
  await expect(idea.getByText('Weltreise · Thailand')).toBeVisible();
  for (const colorScheme of schemes) {
    await page.emulateMedia({ colorScheme, reducedMotion: 'reduce' });
    expect(await seriousViolations(page, 'section[aria-labelledby="ds-idea"]')).toEqual([]);
  }
  for (const link of await idea.getByRole('link').all()) {
    expect((await link.boundingBox())!.height).toBeGreaterThanOrEqual(44);
  }
  await idea.locator('a.row').click();
  await expect(page).toHaveURL(/\/recipe\/green-haehnchen-reis$/);
});
