import type { CDPSession, Locator, Page } from '@playwright/test';

// One session per page, never detached: detaching ends Playwright's setOffline for the page.
const sessions = new WeakMap<Page, CDPSession>();

// Drags one row's grip to another one's place (or down or up to a height on the screen): with a finger where the profile has one (real touch
// events through the browser, so touch-action and the sheet's own gestures count), else by mouse.
// "held" looks at the page before the row is let go.
export async function dragRow(page: Page, from: Locator, to: Locator | number, held?: (x: number, y: number) => Promise<void>): Promise<void> {
  const a = (await from.boundingBox())!;
  const x = a.x + a.width / 2;
  const y = a.y + a.height / 2;
  const place = async (row: Locator) => {
    const b = (await row.boundingBox())!;
    return a.y === b.y ? y : b.y + b.height * (b.y > a.y ? 0.8 : 0.2);
  };
  const end = typeof to === 'number' ? to : await place(to);
  const steps = 12;
  const at = (i: number) => y + ((end - y) * i) / steps;

  if (!await page.evaluate(() => navigator.maxTouchPoints > 0)) {
    await page.mouse.move(x, y);
    await page.mouse.down();
    await page.mouse.move(x, end, { steps });
    await held?.(x, end);
    await page.mouse.up();
    return;
  }
  const cdp = sessions.get(page) ?? await page.context().newCDPSession(page);
  sessions.set(page, cdp);
  const touch = (type: string, touchPoints: { x: number; y: number }[]) =>
    cdp.send('Input.dispatchTouchEvent', { type: type as 'touchStart', touchPoints });
  await touch('touchStart', [{ x, y }]);
  for (let i = 1; i <= steps; i++) await touch('touchMove', [{ x, y: at(i) }]);
  await held?.(x, end);
  await touch('touchEnd', []);
}
