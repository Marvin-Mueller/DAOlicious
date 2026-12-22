import type { Locator } from '@playwright/test';
import { test, expect, openPersonSheet } from './fixtures';

// Windows high contrast replaces every colour and drops shadows, so a state that only a fill
// showed disappears without a trace (css/forced-colors.css gives it back).

test.skip(({ isMobile }) => !isMobile, 'The same styles on every width; the phone is enough.');
test.use({ contextOptions: { forcedColors: 'active' } });

const style = (target: Locator, property: string, pseudo?: string): Promise<string> =>
  target.evaluate((el, [p, ps]) => getComputedStyle(el, ps).getPropertyValue(p!), [property, pseudo] as const);

/** What a system colour is on this machine, as the browser reports it. */
const system = (target: Locator, name: string): Promise<string> =>
  target.page().evaluate(color => {
    const probe = document.createElement('i');
    probe.style.cssText = `forced-color-adjust: none; color: ${color}`;
    document.body.append(probe);
    const value = getComputedStyle(probe).color;
    probe.remove();
    return value;
  }, name);

test('High contrast: the traffic light keeps its own colours and the card its edge', async ({ page }) => {
  const dots: string[] = [];
  for (const id of ['yellow-kartoffelstock', 'red-shakshuka']) {
    await page.goto(`/recipe/${id}`);
    const panel = page.locator('.verdict-panel').first();
    const dot = panel.locator('.verdict__dot').first();
    await expect(dot).toBeVisible();
    dots.push(await style(dot, 'background-color'));
    expect(await style(dot, 'outline-style')).toBe('solid');
    expect(await style(panel, 'outline-style')).toBe('solid');
    expect(dots).not.toContain(await system(dot, 'Canvas'));
  }
  expect(dots[0]).not.toBe(dots[1]);
});

test('High contrast: a tapped switch shows on and off', async ({ page }) => {
  await page.goto('/profile/person/standard');
  await openPersonSheet(page, 'intolerances');
  const toggle = page.locator('.settings-sheet:popover-open .switch:not(:disabled)').first();
  const wasOn = await toggle.isChecked();
  const look = async () => ({ track: await style(toggle, 'background-color'), knob: await style(toggle, 'background-color', '::after') });
  const colours = async (on: boolean) => ({
    track: await system(toggle, on ? 'Highlight' : 'Canvas'),
    knob: await system(toggle, on ? 'HighlightText' : 'CanvasText'),
  });

  await expect.poll(look).toEqual(await colours(wasOn));
  await toggle.click();
  await expect(toggle).toBeChecked({ checked: !wasOn });
  await expect.poll(look).toEqual(await colours(!wasOn));
  // Not saved: the household stays as the other specs know it.
});

test('High contrast: the chosen chip, segment and tab stand out', async ({ page }) => {
  await page.goto('/shopping');
  const highlight = await system(page.locator('body'), 'Highlight');
  expect(await style(page.locator('.segmented__item[aria-current="page"]').first(), 'background-color')).toBe(highlight);
  expect(await style(page.locator('.tabbar .nav-item.active .nav-item__pill'), 'background-color')).toBe(highlight);
  // Nothing shines through the floating bar.
  expect(await style(page.locator('.tabbar'), 'background-color')).toBe(await system(page.locator('body'), 'Canvas'));

  await page.goto('/design');
  const chips = page.locator('.chip-choices .chip:has(input[type="radio"])');
  const free = chips.filter({ has: page.locator('input:not(:checked)') }).first();
  const name = (await free.innerText()).trim();
  await free.click();
  const chosen = chips.filter({ hasText: name }).filter({ has: page.locator('input:checked') }).first();
  await expect.poll(() => style(chosen, 'background-color')).toBe(highlight);
});

test('High contrast: the field you type in has a ring, the page title has none', async ({ page }) => {
  await page.goto('/shopping');
  const field = page.locator('.main .input:visible').first();
  await field.click();
  expect(await style(field, 'outline-style')).toBe('solid');
  expect(await style(field, 'outline-width')).toBe('3px');

  await page.locator('.tabbar a[href="/week"]').click();
  const title = page.locator('h1');
  await expect(title).toBeFocused();
  expect(await style(title, 'outline-style')).toBe('none');
});

test('High contrast: a ring in a clipped box stays inside it', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin');
  await page.getByRole('button', { name: 'Mehr', exact: true }).click();
  const row = page.locator('#recipe-more').getByRole('button', { name: 'Rezept löschen' });
  await expect(row).toBeVisible();
  // A key press first, so the browser treats the focus as keyboard focus.
  await page.keyboard.press('Tab');
  await row.focus();
  expect(await style(row, 'outline-style')).toBe('solid');
  expect(await style(row, 'outline-width')).toBe('3px');
  expect(parseFloat(await style(row, 'outline-offset'))).toBeLessThan(0);
});

test('High contrast: the number in a chosen segment is readable', async ({ page }) => {
  await page.goto('/roadmap');
  const chosen = page.locator('.segmented__item[aria-current="page"]');
  const text = await system(chosen, 'HighlightText');
  expect(await style(chosen, 'color')).toBe(text);
  expect(await style(chosen.locator('.roadmap__count'), 'color')).toBe(text);
});

test('High contrast: today stands out in the day strip', async ({ page }) => {
  await page.goto('/week');
  const today = page.locator('.plan-strip__day.is-today');
  expect(await style(today, 'background-color')).toBe(await system(today, 'Highlight'));
  expect(await style(today, 'color')).toBe(await system(today, 'HighlightText'));
  expect(await style(page.locator('.plan-strip__day:not(.is-today)').first(), 'outline-style')).toBe('solid');
});

test.describe('dark', () => {
  test.use({ colorScheme: 'dark' });

  test('High contrast: the substitute in a preparation step is readable', async ({ page }) => {
    await page.goto('/recipe/yellow-kartoffelgratin');
    const chip = page.locator('mark.adapted--step').first();
    await expect(chip).toBeAttached();
    expect(await style(chip, 'color')).toBe(await system(chip, 'CanvasText'));
    expect(await style(chip, 'background-color')).toBe(await system(chip, 'Canvas'));
    // The browser's backplate behind the text is in no computed colour; only `none` removes it.
    expect(await style(chip, 'forced-color-adjust')).toBe('none');
  });
});
