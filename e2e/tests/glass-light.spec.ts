import { test, expect } from './fixtures';
import type { Page } from '@playwright/test';

// The light on the floating glass follows the tilt of the phone (js/glass-sheen.js), and a
// recipe's glass takes a hint of its photo's colour (css/glass.css).

const tilt = (page: Page, gamma: number) => page.evaluate(async g => {
  window.dispatchEvent(new DeviceOrientationEvent('deviceorientation', { alpha: 0, beta: 45, gamma: g }));
  await new Promise(resolve => { requestAnimationFrame(() => requestAnimationFrame(resolve)); });
}, gamma);

test('Tilting the phone moves the light across the tab bar; a tremble does not', async ({ page }) => {
  await page.goto('/recipes');
  const light = () => page.locator('.tabbar').evaluate(el => parseFloat((el as HTMLElement).style.getPropertyValue('--gx')));
  await tilt(page, 0);
  const middle = await light();
  await tilt(page, 0.2);
  expect(await light()).toBe(middle);
  await tilt(page, 20);
  expect(await light()).toBeGreaterThan(middle + 50);
});

test('With reduced motion the light stays put', async ({ page }) => {
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/recipes');
  await tilt(page, 20);
  expect(await page.locator('.tabbar').evaluate(el => (el as HTMLElement).style.getPropertyValue('--gx'))).toBe('');
});

test('A recipe\'s glass is tinted by its photo; asking for more contrast turns that off', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelstock');
  await page.locator('.recipe').evaluate(el => el.style.setProperty('--photo-tone', '#8a3020'));
  const colour = () => page.locator('.section-dock').evaluate(el => getComputedStyle(el).backgroundColor);
  const tinted = await colour();
  await page.emulateMedia({ contrast: 'more' });
  const plain = await colour();
  await page.locator('.recipe').evaluate(el => el.removeAttribute('style'));
  expect(await colour()).toBe(plain);
  await page.emulateMedia({ contrast: 'no-preference' });
  expect(await colour()).not.toBe(tinted);
});
