import type { Locator, Page } from '@playwright/test';
import { test, expect, afterInstant, openPersonSheet } from './fixtures';
import { ownPerson } from './diary-person';

// The check mark of a chip draws itself when the chip is switched on (css/motion.css,
// js/chip-check.js), and only then: not on load, not when the focus merely moves onto it.

// Counts every start and holds the animation, so a test can look at any moment of it.
async function watchDrawing(page: Page): Promise<() => Promise<number>> {
  await page.addInitScript(() => {
    const w = window as unknown as { checkDraws: number };
    w.checkDraws = 0;
    document.addEventListener('animationstart', e => {
      if (e.animationName !== 'check-draw') return;
      w.checkDraws++;
      (e.target as Element).getAnimations().forEach(a => a.pause());
    }, true);
  });
  return () => page.evaluate(() => (window as unknown as { checkDraws: number }).checkDraws);
}

// How much of the mark is still hidden on its right side, halfway through, in percent.
const hiddenHalfway = (chip: Locator) => chip.locator('.chip__check').evaluate(el => {
  const drawing = el.getAnimations().find(a => (a as CSSAnimation).animationName === 'check-draw')!;
  drawing.currentTime = Number(drawing.effect!.getComputedTiming().duration) / 2;
  return Number(/^inset\(0(?:px|%)? ([\d.]+)%/.exec(getComputedStyle(el).clipPath)?.[1] ?? NaN);
});

const finish = (chip: Locator) => chip.locator('.chip__check').evaluate(el => el.getAnimations().forEach(a => a.finish()));

async function expectDrawnOnce(chip: Locator, draws: () => Promise<number>) {
  await expect.poll(draws).toBe(1);
  const hidden = await hiddenHalfway(chip);
  expect(hidden).toBeGreaterThan(0);
  expect(hidden).toBeLessThan(100);
  await finish(chip);
  await expect(chip).not.toHaveAttribute('data-instant-just');
}

test('A diary chip draws its check mark at the tap, not when the page opens with it on', async ({ page }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Haken ${testInfo.project.name}`);
  try {
    const draws = await watchDrawing(page);
    await page.goto(`/diary?person=${personId}`);
    await page.locator('.diary__else summary').click();
    const chip = page.locator('.diary__else button.chip', { hasText: 'Stress' });
    await afterInstant(page, () => chip.click());
    await expectDrawnOnce(chip, draws);

    await page.reload();
    await expect(chip).toHaveAttribute('aria-pressed', 'true');
    await expect(chip.locator('.chip__check')).toBeVisible();
    expect(await draws()).toBe(0);
  } finally {
    await post('/profile/delete', { id: personId });
  }
});

test('A checkbox chip draws its check mark on the change, not when the focus moves onto it', async ({ page }) => {
  const draws = await watchDrawing(page);
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const chips = page.locator('label.chip:has(input[name="avoid"])').filter({ visible: true });
  const chip = chips.first();
  await chip.click();
  await expect(chip.locator('input')).toBeChecked();
  await expectDrawnOnce(chip, draws);

  await chips.nth(1).locator('input').focus();
  await page.keyboard.press('Shift+Tab');
  await expect(chip.locator('input')).toBeFocused();
  expect(await draws()).toBe(1);

  await chip.click();
  await expect(chip.locator('input')).not.toBeChecked();
  await expect(chip).not.toHaveAttribute('data-instant-just');
  expect(await draws()).toBe(1);
});

test('A chip hidden while its check mark draws stays still when it is shown again', async ({ page }) => {
  const draws = await watchDrawing(page);
  await page.goto('/profile/person/new');
  await openPersonSheet(page, 'allergies');
  const chip = page.locator('label.chip:has(input[name="avoid"])').filter({ visible: true }).first();
  await chip.click();
  await expect.poll(draws).toBe(1);
  await expect(chip).toHaveAttribute('data-instant-just');

  const element = (await chip.elementHandle())!;
  await element.evaluate(el => { (el as HTMLElement).style.display = 'none'; });
  await expect.poll(() => element.evaluate(el => el.hasAttribute('data-instant-just'))).toBe(false);
  await element.evaluate(el => { (el as HTMLElement).style.display = ''; });
  await expect(chip.locator('.chip__check')).toBeVisible();
  expect(await draws()).toBe(1);
});
