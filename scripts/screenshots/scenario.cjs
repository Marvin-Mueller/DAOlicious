// Fills the demo app with a small, made-up household so the README screenshots show
// the app in use: two people, a favourite, a week plan, a shopping list, a diary entry.
// Everything goes through the UI like a person would do it, so the script keeps working
// when the stored file formats change. Names and data are invented (no real people).
'use strict';

const RECIPES = {
  chicken: '/recipe/green-haehnchen-reis',
  gratin: '/recipe/yellow-kartoffelgratin',
  pasta: '/recipe/yellow-pasta-cremefraiche',
};

/** Submits an enhanced form and waits until the page has settled again. */
async function settle(page, action) {
  await action();
  await page.waitForLoadState('networkidle');
  await page.waitForTimeout(300);
}

async function setToggle(page, id, on) {
  const box = page.locator(`#${id}`);
  if ((await box.isChecked()) !== on) await page.locator(`label[for="${id}"]`).click();
}

/** Opens one group of the person page as its sheet; the choices stay in the one form. */
async function openSheet(page, id) {
  await page.getByTestId(`person-row-${id}`).click();
  await page.locator(`#person-${id}`).waitFor();
}

async function closeSheet(page) {
  await page.locator('.settings-sheet:popover-open .settings-sheet__close').click();
}

async function savePerson(page, { path, name, histamine, lactose, dislikes = [], avoid = [] }) {
  await page.goto(path);
  await page.locator('#name').fill(name);
  await openSheet(page, 'intolerances');
  await setToggle(page, 'histamine', histamine);
  await setToggle(page, 'lactose', lactose);
  await closeSheet(page);
  if (avoid.length) {
    await openSheet(page, 'allergies');
    for (const value of avoid) {
      await page.locator('#person-allergies label.chip', { has: page.locator(`input[name=avoid][value="${value}"]`) }).click();
    }
    await closeSheet(page);
  }
  if (dislikes.length) {
    await openSheet(page, 'taste');
    for (const word of dislikes) {
      await page.locator('#dislikes-input').fill(word);
      await settle(page, () => page.locator('#dislikes-input').press('Enter'));
    }
    await closeSheet(page);
  }
  await settle(page, () => page.locator('form[action="/profile/save"] .person-form__footer button').click());
}

/** Plans a recipe from its page: the dock's "Plan" opens the plan sheet. */
async function planRecipe(page, recipe, dayIndex) {
  await page.goto(recipe);
  await page.locator('.section-dock [data-tour=plan]').click();
  const day = page.locator('#plan-sheet select[name=day]');
  const value = await day.locator('option').nth(dayIndex).getAttribute('value');
  await day.selectOption(value);
  await settle(page, () => page.locator('#plan-sheet button[type=submit]').click());
}

async function run(page) {
  // The person "Standard" becomes Alex; Sam only avoids lactose and dislikes courgette.
  await savePerson(page, { path: '/profile/person/standard', name: 'Alex', histamine: true, lactose: true });
  await savePerson(page, {
    path: '/profile/person/new', name: 'Sam', histamine: false, lactose: true,
    avoid: ['TreeNuts'], dislikes: ['Zucchini'],
  });

  await page.goto('/');
  // The tour offer for new users would cover the list; close it like a returning user.
  const closeHint = page.locator('.news-hint__close').first();
  if (await closeHint.count()) await settle(page, () => closeHint.click());

  await page.goto(RECIPES.gratin);
  await settle(page, () => page.locator('form[action="/recipes/favorite"] button').click());

  await planRecipe(page, RECIPES.chicken, 0);
  await planRecipe(page, RECIPES.gratin, 1);
  await planRecipe(page, RECIPES.pasta, 3);

  for (const recipe of [RECIPES.gratin, RECIPES.chicken]) {
    await page.goto(recipe);
    await settle(page, () => page.locator('button[form="shop-cta"]').click());
  }

  await page.goto('/diary');
  await page.locator('button[popovertarget="diary-meal"]').first().click();
  // Today's planned dish is offered as a one-tap chip.
  await settle(page, () => page.locator('#diary-meal .diary__planned').first().click());
}

module.exports = { run, RECIPES };
