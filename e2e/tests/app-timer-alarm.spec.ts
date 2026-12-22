import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Page } from '@playwright/test';
import { test, expect } from './fixtures';

// The native app rings cooking timers as system notifications (docs/plans/native-app.md, 18c-4e).
// Its scripts run here on the web's pages, with a stand-in for the device.

const recipe = '/recipe/yellow-pasta-cremefraiche';
const cook = `${recipe}/cook`;
const appScript = (name: string) => readFileSync(join(__dirname, '../../src/DAOlicious.App/wwwroot', name), 'utf8');

type Alarm = { id: string; label: string; end: number; url: string };

// Like in the app: one device for all pages, a web view each over the same storage, and a
// sound only on the page on screen.
async function openInApp(page: Page, path: string) {
  await page.addInitScript(() => {
    new MutationObserver((_, seen) => {
      if (!document.documentElement) return;
      document.documentElement.setAttribute('data-app', '');
      seen.disconnect();
    }).observe(document, { childList: true });
    const w = window as any;
    w.beeps = 0;
    const start = OscillatorNode.prototype.start;
    OscillatorNode.prototype.start = function (...args) { w.beeps += 1; start.apply(this, args); };
  });
  await page.goto(path);
  await page.evaluate(appScript('timer-alarms.js')); // a script tag would be stopped by the web's content security policy
  await page.evaluate(async () => {
    await (window as any).daoTimerAlarms.connect({
      invokeMethodAsync: async (method: string, json: string) => {
        if (method === 'SetAsync') { localStorage.setItem('test-alarms', json); return; }
        if (localStorage.getItem('test-silent')) return [];
        return JSON.parse(localStorage.getItem('test-alarms') ?? '[]').map((alarm: { id: string }) => alarm.id);
      },
    });
  });
  await page.mouse.click(3, 420); // each web view needs a touch before it can make a sound
}

const alarms = (page: Page) =>
  page.evaluate(() => JSON.parse(localStorage.getItem('test-alarms') ?? '[]') as Alarm[]);
const beeps = (page: Page) => page.evaluate(() => (window as any).beeps as number);
const startTimer = (page: Page, seconds: number) =>
  page.evaluate(s => (window as any).daoCook.startTimer({ seconds: s, label: 'Pasta' }), seconds);
const finished = (page: Page) =>
  expect.poll(() => page.evaluate(() => (window as any).daoCook.timers()[0]?.rung)).toBe(true);
const setVisible = (page: Page, visible: boolean) =>
  page.evaluate(on => {
    Object.defineProperty(document, 'visibilityState', { value: on ? 'visible' : 'hidden', configurable: true });
    document.dispatchEvent(new Event('visibilitychange'));
  }, visible);

test('A started timer goes to the device with its step, a cancelled one is taken back', async ({ page }) => {
  await openInApp(page, cook);
  await page.getByRole('button', { name: 'Timer stellen' }).click();
  await page.getByRole('button', { name: 'Timer starten' }).click();

  await expect.poll(async () => (await alarms(page)).length).toBe(1);
  const [alarm] = await alarms(page);
  expect(alarm.label).toContain('5 Min.');
  expect(alarm.url).toContain(cook);
  expect(alarm.end - Date.now()).toBeGreaterThan(290_000);

  await page.evaluate(id => (window as any).daoCook.removeTimer(id), alarm.id);
  await expect.poll(async () => (await alarms(page)).length).toBe(0);
});

test('The page stays quiet for a timer the system rings for', async ({ page }) => {
  await openInApp(page, cook);
  await startTimer(page, 1);
  await finished(page);
  expect(await beeps(page)).toBe(0);
});

test('The page rings when notifications were switched off after the start', async ({ page }) => {
  await openInApp(page, cook);
  await startTimer(page, 2);
  await page.evaluate(() => localStorage.setItem('test-silent', '1'));
  await finished(page);
  expect(await beeps(page)).toBe(3);
});

test('The page rings when the device does not answer', async ({ page }) => {
  await openInApp(page, cook);
  await page.evaluate(() => (window as any).daoTimerAlarms.connect({ invokeMethodAsync: () => new Promise(() => {}) }));
  await startTimer(page, 1);
  await finished(page);
  expect(await beeps(page)).toBe(3);
});

test('The recipe page stays quiet for a timer that was started in cooking mode', async ({ page, context }) => {
  await openInApp(page, recipe);
  await setVisible(page, false);

  const cooking = await context.newPage();
  await openInApp(cooking, cook);
  await startTimer(cooking, 1);
  await setVisible(cooking, false);
  await cooking.waitForTimeout(1500); // it ends while neither page is on screen
  expect(await cooking.evaluate(() => (window as any).daoCook.timers()[0].rung)).toBe(false);

  await setVisible(page, true);
  await finished(page);
  expect(await beeps(page)).toBe(0);
  expect(await beeps(cooking)).toBe(0);
});

test('A tapped notification moves the open cooking mode back to the step of its timer', async ({ page }) => {
  await openInApp(page, cook);
  await page.evaluate(appScript('device.js'));
  await page.evaluate(() => { (window as any).daoCook.go(1); (window as any).daoCook.go(1); });
  await expect(page.locator('#schritt-2')).toHaveClass(/is-current/);

  await page.evaluate(path => (window as any).daoDevice.jump(path), `${cook}#schritt-1`);
  await expect(page.locator('#schritt-1')).toHaveClass(/is-current/);
  await expect(page).toHaveURL(/#schritt-1$/);
});
