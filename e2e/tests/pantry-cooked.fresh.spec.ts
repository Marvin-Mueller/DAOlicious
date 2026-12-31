import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import { deletePerson, ownPerson } from './diary-person';

// docs/features/after-cooking.md: "Fertig" takes what was cooked out of "Zu Hause" by itself, asks
// only about a row without an amount, and one tap puts everything back.
// A recipe no other spec finishes: the same dish within hours counts as one cooking.
// Fresh household (*.fresh.spec.ts): the shared demo household's pantry changes in other specs.
test('After cooking: what was used leaves "At home", and "Rückgängig" puts it back', async ({ page }) => {
  await page.goto('/shopping/pantry');
  await page.locator('#pantry-add-name').fill('Basmatireis');
  await afterPost(page, () => page.getByRole('button', { name: 'Zu Hause eintragen' }).click());
  const row = page.getByRole('button', { name: /^Basmatireis: / });
  await expect(row).toBeVisible();

  await page.goto('/recipe/green-haehnchen-reis/cook');
  // Page through to the last screen like a person.
  const step = page.locator('.cook-step.is-current');
  const next = step.getByRole('link', { name: 'Weiter' });
  while (await next.isVisible()) await next.click();

  await expect(step.getByText('Jetzt leer?')).toBeVisible();
  await step.locator('.chip', { hasText: 'Basmatireis' }).click();
  await expectNoHorizontalScroll(page);
  await step.getByRole('button', { name: 'Fertig', exact: true }).click();

  await expect(page).toHaveURL(/\/recipe\/green-haehnchen-reis\?cooked=/);
  await expect(page.locator('[data-cooked]')).toContainText('Zu Hause abgezogen: Basmatireis');
  await expectNoHorizontalScroll(page);

  await page.goto('/shopping/pantry');
  await expect(row).toHaveCount(0);
  await page.locator('[data-history-link]').click();
  await expect(page).toHaveURL(/\/history\?from=pantry$/);
  const entry = page.locator('[data-history="Cooked"]').first();
  await afterPost(page, () => entry.getByRole('button', { name: 'Rückgängig' }).click());
  await expect(entry).toHaveClass(/history__row--undone/);
  await page.locator('.back-link').click();
  await expect(page).toHaveURL(/\/shopping\/pantry$/);
  await expect(row).toBeVisible();
});

// The demo household is histamine-sensitive: the rest goes into the freezer, not into tomorrow's plan.
test('After cooking: what is left can be said later on "Today", and taken back', async ({ page }) => {
  await page.goto('/recipe/green-haehnchen-reis/cook');
  const step = page.locator('.cook-step.is-current');
  const next = step.getByRole('link', { name: 'Weiter' });
  while (await next.isVisible()) await next.click();
  await expect(step.getByRole('radio', { name: '0' })).toBeChecked();
  await step.getByRole('button', { name: 'Fertig' }).click();
  await expect(page).toHaveURL(/\/recipe\/green-haehnchen-reis/);
  await expect(page).not.toHaveURL(/\/cook/);

  await page.goto('/');
  const left = page.getByTestId('today-left').filter({ hasText: 'Basmatireis' });
  await left.locator('summary').click();
  await afterPost(page, () => left.getByRole('button', { name: '2 Portionen' }).click());
  await expect(left).toContainText('2 Portionen einfrieren');
  await expect(left).toContainText('Im Kühlschrank bildet sich Histamin.');
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => left.getByRole('button', { name: /rückgängig/i }).click());
  await expect(left).toContainText('etwas übrig?');
});

// Without histamine intolerance at the table the rest is planned for tomorrow, and freezing it is one tap.
// A dish no other spec finishes: finished again within hours it would be the same cooking, with the other spec's table.
test('After cooking: portions picked on the last screen are planned, then frozen instead', async ({ page }) => {
  const { personId } = await ownPerson(page, `Reste ${Date.now() % 100000}`);
  try {
    await page.context().addCookies([{ name: 'dao-fuer', value: personId, url: page.url() }]);
    await page.goto('/recipe/yellow-pasta-cremefraiche/cook');
    const step = page.locator('.cook-step.is-current');
    const next = step.getByRole('link', { name: 'Weiter' });
    while (await next.isVisible()) await next.click();
    const portions = step.getByRole('group', { name: 'Portionen übrig?' });
    await portions.locator('label', { hasText: '2' }).click();
    await expect(portions.getByRole('radio', { name: '2' })).toBeChecked();
    await step.getByRole('button', { name: 'Fertig' }).click();

    await expect(page).toHaveURL(/\/recipe\/yellow-pasta-cremefraiche\?cooked=/);
    // After midnight the kitchen's day still runs, and its tomorrow is called today.
    const planned = /2 Portionen für (morgen|heute) eingeplant/;
    const toast = page.locator('[data-cooked]');
    await expect(toast).toContainText(planned);
    await expectNoHorizontalScroll(page);

    // The dish is today's only one and leads the card: what is left of it is said there, once and without its name again.
    await page.goto('/');
    await expect(page.getByTestId('today-left').filter({ hasText: '2 Portionen' })).toHaveCount(1);
    const left = page.locator('.today-card__lead').getByTestId('today-left');
    await expect(left).toContainText(planned);
    await expect(left).not.toContainText('Pasta');
    await expectNoHorizontalScroll(page);

    await afterPost(page, () => left.getByRole('button', { name: 'Lieber einfrieren' }).click());
    const frozen = page.getByTestId('today-left').filter({ hasText: '2 Portionen einfrieren' });
    await expect(frozen).toContainText('Pasta');
    await expect(frozen).not.toContainText('Histamin');

    // Other fresh specs count what is planned and frozen.
    await afterPost(page, () => frozen.getByRole('button', { name: /rückgängig/i }).click());
    await expect(frozen).toHaveCount(0);
  } finally {
    await deletePerson(page, personId);
  }
});
