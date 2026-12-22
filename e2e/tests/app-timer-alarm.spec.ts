import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test, expect } from './fixtures';

// The native app rings cooking timers as system notifications (docs/plans/native-app.md, 18c-4e).
// Its script runs here on the web's cooking page, with a stand-in for the device.

const cook = '/recipe/yellow-pasta-cremefraiche/cook';
const script = readFileSync(join(__dirname, '../../src/DAOlicious.App/wwwroot/timer-alarms.js'), 'utf8');

type Alarm = { id: string; label: string; end: number; url: string };

test.beforeEach(async ({ page }) => {
  await page.goto(cook);
  await page.evaluate(script); // a script tag would be stopped by the web's content security policy
  await page.evaluate(async () => {
    const w = window as any;
    w.sent = [];
    await w.daoTimerAlarms.connect({
      invokeMethodAsync: async (method: string, json?: string) => {
        if (method !== 'SetAsync') return [];
        w.sent.push(JSON.parse(json!));
        return w.sent.at(-1).map((alarm: { id: string }) => alarm.id);
      },
    });
  });
});

const last = (page: import('@playwright/test').Page) =>
  page.evaluate(() => (window as any).sent.at(-1) as Alarm[] | undefined);

test('A started timer goes to the device with its step, a cancelled one is taken back', async ({ page }) => {
  await page.getByRole('button', { name: 'Timer stellen' }).click();
  await page.getByRole('button', { name: 'Timer starten' }).click();

  await expect.poll(async () => (await last(page))?.length).toBe(1);
  const [alarm] = (await last(page))!;
  expect(alarm.label).toContain('5 Min.');
  expect(alarm.url).toContain(cook);
  expect(alarm.end - Date.now()).toBeGreaterThan(290_000);

  await page.evaluate(id => (window as any).daoCook.removeTimer(id), alarm.id);
  await expect.poll(async () => (await last(page))?.length).toBe(0);
});

test('The page stays quiet for a timer the system rings for, and rings when the system may not', async ({ page }) => {
  const beeps = (allowed: boolean) =>
    page.evaluate(async ok => {
      const w = window as any;
      let count = 0;
      const start = OscillatorNode.prototype.start;
      OscillatorNode.prototype.start = function (...args) { count += 1; start.apply(this, args); };
      await w.daoTimerAlarms.connect({ invokeMethodAsync: async (_: string, json = '[]') => (ok ? JSON.parse(json).map((t: { id: string }) => t.id) : []) });
      w.daoCook.startTimer({ seconds: 1, label: 'Pasta' });
      await new Promise(done => setTimeout(done, 2500));
      OscillatorNode.prototype.start = start;
      w.daoCook.timers().forEach((t: { id: string }) => w.daoCook.removeTimer(t.id));
      return count;
    }, allowed);

  expect(await beeps(true)).toBe(0);
  expect(await beeps(false)).toBe(3);
});
