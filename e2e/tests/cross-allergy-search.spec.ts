import type { Page } from '@playwright/test';
import { test, expect, expectNoHorizontalScroll, openPersonSheet } from './fixtures';

test.afterEach(async ({ context }) => {
  await context.clearCookies({ name: 'dao-lang' });
});

// The search of the allergy picker also knows allergies that are no choice themselves: it shows
// the choices they can cross-react with and one line why. Nothing is ticked or saved here.
const chip = (page: Page, trait: string) =>
  page.locator('label.chip', { has: page.locator(`input[name="avoid"][value="${trait}"]`) });
const box = (page: Page, trait: string) => page.locator(`input[name="avoid"][value="${trait}"]`);

test('Searching "Milben" leads to crustaceans and molluscs, and the person picks', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const all = page.locator('details.traits__all');
  await all.locator('.more__summary').click();
  const search = all.getByRole('searchbox');
  const leads = all.locator('[data-trait-lead]:visible');
  await expect(leads).toHaveCount(0);

  await search.fill('Milben');
  await expect(chip(page, 'Crustaceans')).toBeVisible();
  await expect(chip(page, 'Molluscs')).toBeVisible();
  await expect(chip(page, 'Sesame')).toBeHidden();
  await expect(all.locator('[data-trait-none]')).toBeHidden();
  await expect(leads).toHaveCount(1);
  await expect(leads).toContainText('Milbenallergie');
  await expect(leads.getByRole('link')).toHaveAttribute('href', /^https:\/\/www\.aha\.ch\//);
  await expectNoHorizontalScroll(page);

  // Only a suggestion: nothing is ticked until the person taps, and one tap ticks one choice.
  await expect(box(page, 'Crustaceans')).not.toBeChecked();
  await chip(page, 'Crustaceans').click();
  await expect(box(page, 'Crustaceans')).toBeChecked();
  await expect(box(page, 'Molluscs')).not.toBeChecked();
  await expect(search).toHaveValue('Milben');
  await expect(leads).toHaveCount(1);

  await search.fill('');
  await expect(leads).toHaveCount(0);
  await expect(chip(page, 'Sesame')).toBeVisible();
});

test('Other cross-allergies lead to their food, a food name or a word half typed does not', async ({ page }) => {
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const all = page.locator('details.traits__all');
  await all.locator('.more__summary').click();
  const search = all.getByRole('searchbox');
  const leads = all.locator('[data-trait-lead]:visible');

  for (const [words, trait] of [
    ['Katzenallergie', 'Pork'], ['Vögel', 'Egg'], ['zeckenbiss', 'MammalMeat'], ['Schalentiere', 'Molluscs'],
  ]) {
    await search.fill(words);
    await expect(leads).toHaveCount(1);
    await expect(chip(page, trait)).toBeVisible();
    await expect(chip(page, 'Gluten')).toBeHidden();
  }
  // Egg is a common choice above the search, so the panel says where it is.
  await search.fill('Federn');
  await expect(all.locator('[data-trait-above]')).toBeVisible();

  // Latex is a choice of its own, found by its name.
  await search.fill('Latex');
  await expect(chip(page, 'LatexFruits')).toBeVisible();
  await expect(leads).toHaveCount(0);

  for (const words of ['ka', 'Mil', 'krebs']) {
    await search.fill(words);
    await expect(leads).toHaveCount(0);
  }
});

// People type the allergy as they say it, in every language: the lead is the one with this trait.
const said: Record<string, { leads: [string, string][]; none: string[] }> = {
  de: {
    leads: [
      ['Milbenallergie', 'Crustaceans'], ['Hausstaubmilbenallergie', 'Crustaceans'], ['Stauballergie', 'Crustaceans'],
      ['Federallergie', 'Egg'], ['Vogelfederallergie', 'Egg'], ['Tierhaarallergie', 'Pork'],
      ['Allergie gegen Katzen', 'Pork'], ['Zeckenbisse', 'MammalMeat'], ['Allergie auf Fleisch', 'MammalMeat'],
    ],
    none: ['Allergie', 'allergisch gegen', 'Federkohl', 'Staubzucker', 'Latexallergie'],
  },
  en: {
    leads: [
      ['cat', 'Pork'], ['cat allergy', 'Pork'], ['allergic to cats', 'Pork'], ['tick allergy', 'MammalMeat'],
      ['allergic to meat', 'MammalMeat'], ['mite allergy', 'Crustaceans'], ['dust mite allergy', 'Crustaceans'],
      ['dust allergy', 'Crustaceans'], ['feather allergy', 'Egg'], ['shellfish allergy', 'Crustaceans'],
    ],
    none: ['allergy', 'allergic to', 'catfish', 'latex allergy', 'ca'],
  },
  es: {
    leads: [
      ['alergia al gato', 'Pork'], ['alérgica a los gatos', 'Pork'], ['alergia a los ácaros', 'Crustaceans'],
      ['alergia al polvo', 'Crustaceans'], ['alergia a la carne', 'MammalMeat'], ['alergia a las plumas', 'Egg'],
    ],
    none: ['alergia', 'alergia al', 'Alergia al látex', 'pol', 'ave', 'leche en polvo'],
  },
  'gsw-be': { leads: [['Chatzenallergie', 'Pork'], ['Stouballergie', 'Crustaceans']], none: ['Allergie'] },
  'gsw-zh': { leads: [['Chatzenallergie', 'Pork'], ['Vogelallergie', 'Egg']], none: ['Allergie'] },
};

for (const [lang, { leads: found, none }] of Object.entries(said)) {
  test(`The allergy as people say it leads to its food, the word "allergy" alone does not (${lang})`, async ({ page, context, baseURL }) => {
    await context.addCookies([{ name: 'dao-lang', value: lang, url: baseURL! }]);
    await page.goto('/profile/person/new');
    await openPersonSheet(page, 'allergies');
    const all = page.locator('details.traits__all');
    await all.locator('.more__summary').click();
    const search = all.getByRole('searchbox');
    const leads = all.locator('[data-trait-lead]:visible');

    for (const [words, trait] of found) {
      await search.fill(words);
      await expect(leads, words).toHaveCount(1);
      await expect(leads, words).toHaveAttribute('data-trait-lead', new RegExp(`\\b${trait}\\b`));
      await expect(chip(page, trait), words).toBeVisible();
    }
    for (const words of none) {
      await search.fill(words);
      await expect(leads, words).toHaveCount(0);
    }
  });
}
