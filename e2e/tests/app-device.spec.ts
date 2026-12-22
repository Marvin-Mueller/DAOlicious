import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { expect, test, type Page } from '@playwright/test';

// The native app's device bridge (src/DAOlicious.App/wwwroot/device.js) against the web app's own
// markup: what a component does on the web must reach the device in the app. The device is a stub.
const bridge = readFileSync(join(__dirname, '../../src/DAOlicious.App/wwwroot/device.js'), 'utf8');

type Call = [method: string, ...args: unknown[]];

const connect = async (page: Page, agree = true) => {
  await page.evaluate(`(() => { ${bridge} })()`);
  await page.evaluate(yes => {
    const w = window as unknown as { calls: unknown[]; daoDevice: { connect(b: unknown): void } };
    w.calls = [];
    w.daoDevice.connect({
      invokeMethodAsync: (...call: unknown[]) => { w.calls.push(call); return Promise.resolve(yes); },
    });
  }, agree);
};

const calls = (page: Page) => page.evaluate(() => (window as unknown as { calls: Call[] }).calls);

const markup = async (page: Page, html: string) => {
  await page.goto('/help');
  await page.evaluate(content => {
    const box = document.createElement('div');
    box.innerHTML = content;
    document.querySelector('main')!.prepend(box);
    box.querySelector('form')?.addEventListener('submit', e => { e.preventDefault(); box.dataset.sent = ''; });
    box.id = 'probe';
  }, html);
};

// The same shape as RecipeOwnVersionDelete.razor and the other uses of the confirm pattern.
const confirmation = (extra = '', hint = '<p class="hint">Your version goes.</p>') => `
  <details class="confirm">
    <summary class="btn">Discard<span class="visually-hidden"> (Soup)</span></summary>${hint}
    <form method="post"><input type="hidden" name="id" value="1">${extra}
      <button type="submit" class="btn">Yes, discard<span class="visually-hidden"> (Soup)</span></button></form>
  </details>`;

test('the web share call opens the system share sheet at the button', async ({ page }) => {
  await markup(page, '<button type="button" id="go">Share</button>');
  await connect(page);
  await page.evaluate(() => document.getElementById('go')!
    .addEventListener('click', () => { void navigator.share({ title: 'Soup', text: 'Pumpkin' }); }));
  await page.locator('#go').click();

  const [[method, title, text, link, , , width]] = await calls(page);
  expect([method, title, text, link]).toEqual(['ShareAsync', 'Soup', 'Pumpkin', '']);
  expect(width).toBeGreaterThan(0);
});

test('files are refused, so the page falls back to saving them', async ({ page }) => {
  await markup(page, '');
  await connect(page);
  const refused = await page.evaluate(async () => {
    const data = { files: [new File(['x'], 'card.png', { type: 'image/png' })], title: 'Card' };
    return !navigator.canShare(data) && await navigator.share(data).then(() => false, () => true);
  });
  expect(refused).toBe(true);
  expect(await calls(page)).toEqual([]);
});

test('ticks and finished timers reach the device', async ({ page }) => {
  await markup(page, `<label><input type="checkbox" id="check"> Salt</label>
    <button type="button" id="pressed" aria-pressed="false">Rice</button><button type="button" id="plain">Other</button>`);
  await connect(page);
  await page.locator('#check').click();
  await page.locator('#pressed').click();
  await page.locator('#plain').click();
  await page.evaluate(() => { navigator.vibrate([400, 200, 400]); navigator.vibrate(30); navigator.vibrate(0); });

  expect(await calls(page)).toEqual([['Vibrate', false], ['Vibrate', false], ['Vibrate', true], ['Vibrate', false]]);
});

test('a confirmation asks natively and sends the form after a yes', async ({ page }) => {
  await markup(page, confirmation());
  await connect(page);
  await page.locator('#probe summary').click();

  await expect(page.locator('#probe')).toHaveAttribute('data-sent', '');
  expect(await calls(page)).toEqual([['ConfirmAsync', 'Discard (Soup)', 'Your version goes.', 'Yes, discard']]);
  await expect(page.locator('#probe details')).not.toHaveAttribute('open');
});

test('an icon alone asks with its label', async ({ page }) => {
  // The same shape as the removal of an own shop in MarketRow.razor.
  await markup(page, `<details class="confirm">
    <summary class="btn" aria-label="Remove Corner shop"><svg width="20" height="20"></svg></summary>
    <form method="post"><button type="submit" class="btn">Remove shop</button></form></details>`);
  await connect(page);
  await page.locator('#probe summary').click();

  await expect.poll(() => calls(page)).toEqual([['ConfirmAsync', 'Remove Corner shop', '', 'Remove shop']]);
});

test('a second tap neither asks nor sends again', async ({ page }) => {
  await markup(page, confirmation());
  await connect(page);
  const sent = await page.evaluate(async () => {
    const w = window as unknown as { calls: unknown[]; daoDevice: { connect(b: unknown): void } };
    const answers: ((yes: boolean) => void)[] = [];
    w.daoDevice.connect({
      invokeMethodAsync: (...call: unknown[]) => { w.calls.push(call); return new Promise(r => { answers.push(r); }); },
    });
    let count = 0;
    document.querySelector('#probe form')!.addEventListener('submit', () => { count++; });
    const summary = document.querySelector<HTMLElement>('#probe summary')!;
    summary.click();
    summary.click();
    answers.forEach(answer => { answer(true); });
    await new Promise(r => { setTimeout(r); });
    const first = count;
    summary.click(); // answered, so the next tap asks again
    return [first, answers.length];
  });
  expect(sent).toEqual([1, 2]);
});

test('without a native answer the page asks itself', async ({ page }) => {
  await markup(page, confirmation());
  await connect(page);
  await page.evaluate(() => {
    (window as unknown as { daoDevice: { connect(b: unknown): void } }).daoDevice
      .connect({ invokeMethodAsync: () => Promise.reject(new Error('gone')) });
  });
  await page.locator('#probe summary').click();

  await expect(page.locator('#probe details')).toHaveAttribute('open');
  await expect(page.locator('#probe')).not.toHaveAttribute('data-sent');
});

test('without a hint the question names what goes, and a no sends nothing', async ({ page }) => {
  await markup(page, confirmation('', ''));
  await connect(page, false);
  await page.locator('#probe summary').click();

  await expect.poll(() => calls(page)).toEqual([['ConfirmAsync', 'Discard (Soup)', '', 'Yes, discard']]);
  await expect(page.locator('#probe')).not.toHaveAttribute('data-sent');
});

test('a confirmation with a field to fill in keeps its form', async ({ page }) => {
  await markup(page, confirmation('<input name="word" required>'));
  await connect(page);
  await page.locator('#probe summary').click();

  await expect(page.locator('#probe details')).toHaveAttribute('open');
  expect(await calls(page)).toEqual([]);
});
