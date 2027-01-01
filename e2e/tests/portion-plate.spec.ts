import { test, expect, openPersonSheet } from './fixtures';

// The person page answers a choice at once (docs/design/README.md, "Motion"). Nothing is saved here.

test('The plate shows a choice made before its script was there', async ({ page }) => {
  let arrive = () => {};
  const late = new Promise<void>(resolve => { arrive = resolve; });
  await page.route(/\/js\/pages\/portion-plate[^/]*\.js/, async route => { await late; await route.continue(); });
  await page.goto('/profile/person/new', { waitUntil: 'commit' });
  await openPersonSheet(page, 'portion');
  await page.locator('select[name=ageGroup]').selectOption('Toddler');
  await expect(page.locator('[data-portion-share]')).toHaveText('1');
  arrive();
  await expect(page.locator('[data-portion-share]')).toHaveText('½');
});

test('A new word lands, and the others close the gap of a removed one', async ({ page }) => {
  // Every motion started from a script, with what it moves.
  await page.addInitScript(() => {
    const moves: string[] = [];
    Object.assign(window, { moves });
    const animate = Element.prototype.animate;
    Element.prototype.animate = function (frames, options) {
      if (this.matches('.chip-input__chip')) moves.push(Object.keys(frames ?? {}).join('+'));
      return animate.call(this, frames, options);
    };
  });
  const moves = () => page.evaluate(() => (window as unknown as { moves: string[] }).moves);
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'taste');
  // What the field is for stands above it, not only in the words for screen readers.
  expect((await page.locator('#dislikes-label').boundingBox())!.height).toBeGreaterThan(10);
  const input = page.locator('#dislikes-input');
  await expect(input).toHaveAccessibleDescription(/die Ampel bleibt gleich/);
  for (const word of ['Oliven', 'Fenchel']) {
    await input.fill(word);
    await input.press('Enter');
  }
  const chips = page.locator('[data-chip-input]:has(#dislikes-input) .chip-input__chip');
  await expect(chips).toHaveCount(2);
  expect(await moves()).toEqual(['opacity+scale', 'opacity+scale']);

  await chips.first().click();
  await expect(chips).toHaveText(['Fenchel']);
  expect((await moves()).slice(2)).toEqual(['translate']);
});
