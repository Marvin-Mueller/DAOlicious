import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// Timer by dragging the ring (docs/plans/calm-recipe-details.md): a time named in the
// step opens the large timer already set, with its end time; dragging around the ring and the
// arrow keys change it in whole minutes; "Timer starten" starts it. The clock in the bar opens
// it without a time from the step.

const cook = '/recipe/yellow-pasta-cremefraiche/cook';

test('A named time opens the timer set; dragging and keys change it, start runs it', async ({ page }) => {
  await page.goto(cook);
  const step = await page.locator('.timer-chip').first().evaluate(chip => chip.closest('[data-step]')!.id);
  await page.goto(`${cook}#${step}`);
  await page.locator(`#${step} .timer-chip`).first().click();

  const dial = page.getByRole('slider', { name: 'Dauer' });
  await expect(dial).toBeVisible();
  await expect(dial).toHaveAttribute('aria-valuetext', '5:00');
  await expect(page.locator('[data-hero-ends]')).toHaveText(/^endet um \d{2}:\d{2}$/);
  // Nothing runs before it is started.
  await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(0);

  await dial.press('ArrowUp');
  await expect(dial).toHaveAttribute('aria-valuetext', '6:00');
  await expect(page.locator('[data-hero-label]')).toHaveText(/6 Min\.$/);

  const box = (await dial.boundingBox())!;
  const cx = box.x + box.width / 2;
  const cy = box.y + box.height / 2;
  const r = box.width / 2 - 10;
  // A plain touch, here at the 50-minute position, changes nothing (it used to jump to 1:00).
  const at50 = { x: cx - r * Math.sin(Math.PI / 3), y: cy - r * Math.cos(Math.PI / 3) };
  await page.mouse.click(at50.x, at50.y);
  await expect(dial).toHaveAttribute('aria-valuetext', '6:00');
  // From there a quarter turn clockwise, across the top: 15 minutes more.
  await page.mouse.move(at50.x, at50.y);
  await page.mouse.down();
  await page.mouse.move(cx, cy - r, { steps: 4 });
  await page.mouse.move(cx + r * Math.sin(Math.PI / 6), cy - r * Math.cos(Math.PI / 6), { steps: 4 });
  await page.mouse.up();
  await expect(dial).toHaveAttribute('aria-valuetext', '21:00');
  await expectNoHorizontalScroll(page);

  await page.getByRole('button', { name: 'Timer starten' }).click();
  await expect(page.getByRole('slider')).toHaveCount(0);
  await expect(page.locator('[data-hero-left]')).toHaveText(/^2[01]:\d{2}$/);
  await expect(page.locator('[data-hero-ends]')).toHaveText(/^endet um \d{2}:\d{2}$/);
  await page.getByRole('button', { name: 'Zum Schritt' }).click();
  await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(1);
  await expect(page.locator('[data-cook-timers] .cook-timer__label')).toHaveText(/21 Min\./);
});

test('The clock in the bar sets a timer by hand; closing it starts nothing', async ({ page }) => {
  await page.goto(cook);
  await page.getByRole('button', { name: 'Timer stellen' }).click();
  const dial = page.getByRole('slider', { name: 'Dauer' });
  await expect(dial).toHaveAttribute('aria-valuetext', '5:00');
  await expect(page.locator('[data-hero-label]')).toHaveText('Timer: 5 Min.');
  await dial.press('PageDown');
  await dial.press('ArrowDown');
  await expect(dial).toHaveAttribute('aria-valuetext', '1:00'); // never below a minute
  await page.getByRole('button', { name: 'Zum Schritt' }).click();
  await expect(page.locator('[data-timer-hero]')).toBeHidden();
  await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(0);
});

test('The clock opens at its own time at once, not at the last timer\'s', async ({ page }) => {
  await page.goto(cook);
  const time = page.locator('[data-hero-left]');
  await page.locator('[data-timer-new]').click();
  await expect(time).toHaveText('5:00');
  await page.getByRole('slider', { name: 'Dauer' }).press('PageUp');
  await expect(time).toHaveText('10:00');
  await page.getByRole('button', { name: 'Zum Schritt' }).click();

  // Read right after the tap: the view also refreshes itself every second.
  const shown = await page.evaluate(() => {
    document.querySelector<HTMLElement>('[data-timer-new]')!.click();
    return document.querySelector('[data-hero-left]')!.textContent;
  });
  expect(shown).toBe('5:00');
});

/** A page of the native app with a timer that finished a second ago and has not rung yet. */
async function openAppPageWithFinishedTimer(page: Page) {
  // The app's own page carries this mark (src/DAOlicious.App/wwwroot/index.html).
  await page.addInitScript(() => {
    new MutationObserver((_, seen) => {
      if (!document.documentElement) return;
      document.documentElement.setAttribute('data-app', '');
      seen.disconnect();
    }).observe(document, { childList: true });
    if (localStorage.getItem('dao-cook-timers')) return;
    const now = Date.now();
    localStorage.setItem('dao-cook-timers', JSON.stringify([
      { id: `${now}`, label: 'Ofen', start: now - 60_000, end: now - 1000, rung: false, clock: false, url: '/' },
    ]));
  });
  await page.goto(cook);
}

const rung = (page: Page) => page.evaluate(() => JSON.parse(localStorage.getItem('dao-cook-timers') ?? '[]')[0]?.rung);

test('In the native app a page nobody touched shows a finished timer but keeps its ring', async ({ page }) => {
  await openAppPageWithFinishedTimer(page);
  await expect(page.locator('[data-timer-hero]')).toBeVisible();
  await expect(page.locator('[data-cook-announce]')).toContainText('Ofen');
  await expect(page.locator('.cook-timer--done')).toHaveCount(1);
  await page.waitForTimeout(2500); // two ticks
  expect(await rung(page)).toBe(false);

  // The first touch gives the page its sound, and the timer rings. The view shows only once.
  await page.getByRole('button', { name: 'Zum Schritt' }).click();
  await expect.poll(() => rung(page)).toBe(true);
  await expect(page.locator('[data-timer-hero]')).toBeHidden();
});

test('In the native app a key gives the page its sound too', async ({ page }) => {
  await openAppPageWithFinishedTimer(page);
  await expect(page.locator('[data-timer-hero]')).toBeVisible();
  await page.keyboard.press('Tab');
  await expect.poll(() => rung(page)).toBe(true);
});

test('On its own step a running timer stands large in the step, elsewhere in the tray', async ({ page }) => {
  await page.goto('/recipe/yellow-kartoffelgratin/cook');
  const id = await page.locator('[data-step]:has([data-scene="oven"]):has(.timer-chip)').first().getAttribute('id');
  await page.goto(`/recipe/yellow-kartoffelgratin/cook#${id}`);
  const step = page.locator(`#${id}`);
  const row = page.locator('[data-cook-timers] .cook-timer');
  await expect(step.locator('.step-timer')).toBeHidden();

  // A time changed by hand has another label and still belongs to its step.
  await step.locator('.timer-chip').first().click();
  await page.getByRole('slider', { name: 'Dauer' }).press('ArrowUp');
  await page.getByRole('button', { name: 'Timer starten' }).click();
  await page.getByRole('button', { name: 'Zum Schritt' }).click();
  await expect(step.locator('.step-timer__left')).toHaveText(/^4[56]:\d{2}$/);
  await expect(step.locator('.step-picture__time')).toHaveCSS('opacity', '1');
  await expect(row).toBeHidden();
  await step.getByRole('button', { name: '+1 Min.' }).click();
  await expect(step.locator('.step-timer__left')).toHaveText(/^4[67]:\d{2}$/);
  await expectNoHorizontalScroll(page);

  await step.getByRole('link', { name: 'Zurück' }).click();
  await expect(row).toBeVisible();
  // Loaded on another step, the digits wait without their rise: they come in with the step.
  await page.reload();
  await expect(row).toBeVisible();
  await expect(step.locator('.step-timer')).not.toHaveClass(/is-new/);
  await page.locator('.cook-step.is-current').getByRole('link', { name: 'Weiter' }).click();
  await expect(row).toBeHidden();

  // A tap on the digits opens the large view, where it can be cancelled.
  await step.locator('.step-timer__left').click();
  await page.getByRole('button', { name: 'Timer abbrechen' }).last().click();
  await expect(step.locator('.step-timer')).toBeHidden();
  await expect(row).toHaveCount(0);
});

test('The timer in its step holds on a small phone with the largest text, and its tray row is back once the digits are scrolled away', async ({ page, context, baseURL }) => {
  await page.setViewportSize({ width: 320, height: 568 });
  await context.addCookies([{ name: 'dao-text', value: 'sehr-gross', url: baseURL! }]);
  await page.goto('/recipe/yellow-kartoffelgratin/cook');
  const id = await page.locator('[data-step]:has([data-scene="oven"]):has(.timer-chip)').first().getAttribute('id');
  await page.goto(`/recipe/yellow-kartoffelgratin/cook#${id}`);
  const step = page.locator(`#${id}`);
  const row = page.locator('[data-cook-timers] .cook-timer');

  // Hours make the digits seven long.
  await step.locator('.timer-chip').first().click();
  await page.getByRole('slider', { name: 'Dauer' }).press('End');
  await page.getByRole('button', { name: 'Timer starten' }).click();
  await page.getByRole('button', { name: 'Zum Schritt' }).click();
  const digits = step.locator('.step-timer__left');
  await expect(digits).toHaveText(/^3:59:\d{2}$/);
  await expect(digits).toHaveAccessibleName(/^3:59:\d{2}, Timer gross zeigen/);
  await expectNoHorizontalScroll(page);
  const plus = (await step.getByRole('button', { name: '+1 Min.' }).boundingBox())!;
  expect(plus.height).toBeGreaterThanOrEqual(44);
  expect(plus.x + plus.width).toBeLessThanOrEqual(320);

  await digits.evaluate(el => el.scrollIntoView({ block: 'center' }));
  await expect(row).toBeHidden();
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  await expect(digits).not.toBeInViewport();
  await expect(row).toBeVisible();
  await digits.evaluate(el => el.scrollIntoView({ block: 'center' }));
  await expect(row).toBeHidden();
});

test('Behind the tray of another timer the digits count as out of view, so the step\'s timer shows somewhere', async ({ page, context, baseURL }) => {
  await context.addCookies([{ name: 'dao-text', value: 'sehr-gross', url: baseURL! }]);
  for (const size of [{ width: 320, height: 568 }, { width: 375, height: 667 }]) {
    await page.setViewportSize(size);
    await page.goto('/recipe/yellow-kartoffelgratin/cook');
    await page.evaluate(() => localStorage.clear());
    const id = await page.locator('[data-step]:has([data-scene="oven"]):has(.timer-chip)').first().getAttribute('id');
    await page.goto(`/recipe/yellow-kartoffelgratin/cook#${id}`);
    const step = page.locator(`#${id}`);
    await step.locator('.timer-chip').first().click();
    await page.getByRole('button', { name: 'Timer starten' }).click();
    await page.getByRole('button', { name: 'Zum Schritt' }).click();
    await page.locator('[data-timer-new]').click();
    await page.getByRole('button', { name: 'Timer starten' }).click();
    await page.getByRole('button', { name: 'Zum Schritt' }).click();
    await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(2);

    // At rest, and at every place on the way down: the whole digits are free, or the row is there.
    const shown = () => page.evaluate(stepId => {
      const digits = document.querySelector(`#${CSS.escape(stepId)} .step-timer__left`)!.getBoundingClientRect();
      const top = document.querySelector('.cook__top')!.getBoundingClientRect().bottom;
      const tray = document.querySelector('[data-cook-timers]')!.getBoundingClientRect();
      const free = digits.top >= top && digits.bottom <= (tray.height > 0 ? tray.top : innerHeight);
      const rows = [...document.querySelectorAll('[data-cook-timers] .cook-timer')].filter(r => r.getBoundingClientRect().height > 0).length;
      return { free, rows };
    }, id!);
    for (const y of [0, 60, 120, 180, 240, 300]) {
      await page.evaluate(to => window.scrollTo(0, to), y);
      await expect.poll(async () => { const s = await shown(); return s.free ? s.rows >= 1 : s.rows === 2; }, { message: `${size.width} px, scrolled to ${y}` }).toBe(true);
    }
  }
});
