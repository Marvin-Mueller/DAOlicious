import type { Page } from '@playwright/test';

/** Stands in for the clipboard; `granted`: the browser lets the page read it without a tap. */
export async function withClipboard(page: Page, text: string, granted = false): Promise<void> {
  await page.addInitScript(([copied, isGranted]) => {
    const item = { types: ['text/plain'], getType: async () => new Blob([copied as string], { type: 'text/plain' }) };
    Object.defineProperty(navigator, 'clipboard', { configurable: true, value: { read: async () => [item] } });
    Object.defineProperty(navigator, 'permissions', { configurable: true, value: { query: async () => ({ state: isGranted ? 'granted' : 'prompt' }) } });
  }, [text, granted] as const);
}

/** What the app answers for the page behind a link; the real one would need the network. */
export async function withLinkPreview(page: Page, answer: object): Promise<string[]> {
  const asked: string[] = [];
  await page.route('**/import/preview', route => {
    asked.push(route.request().postData() ?? '');
    return route.fulfill({ json: answer });
  });
  return asked;
}
