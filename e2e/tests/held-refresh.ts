import { expect, type Page } from '@playwright/test';

type AppWindow = {
  dao: { refresh: () => void };
  Blazor: { addEventListener: (event: string, listener: () => void) => void };
  __landed?: Promise<void>;
};

// Opens the page and holds back every later request for it until land(). The page's own request is
// caught here, so the spec blocks the service worker: test.use({ serviceWorkers: 'block' }).
export async function openHeld(page: Page, path: string, edit = (html: string) => html, open = () => page.goto(path) as Promise<unknown>) {
  const { pathname } = new URL(path, 'http://localhost');
  let release = () => {};
  const released = new Promise<void>(resolve => { release = resolve; });
  let requests = 0;
  await page.route(url => url.pathname === pathname, async route => {
    const response = await route.fetch();
    if (++requests === 1) {
      await route.fulfill({ response, body: edit(await response.text()) });
      return;
    }
    await released;
    await route.fulfill({ response });
  });
  await open();
  return {
    refresh: () => page.evaluate(() => { (window as unknown as AppWindow).dao.refresh(); }),
    onItsWay: () => expect.poll(() => requests).toBe(2),
    land: async () => {
      // The listener has to be there before the answer: it can land within milliseconds.
      await page.evaluate(() => {
        const w = window as unknown as AppWindow;
        w.__landed = new Promise<void>(resolve => {
          w.Blazor.addEventListener('enhancedload', () => setTimeout(resolve, 0));
        });
      });
      release();
      await page.evaluate(() => (window as unknown as AppWindow).__landed);
    },
  };
}
