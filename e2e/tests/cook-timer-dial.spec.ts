import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Timer by dragging the ring (docs/plans/calm-recipe-details.md, wish 49f stage 2): a time named in the
// step opens the large timer already set, with its end time; dragging around the ring and the
// arrow keys change it in whole minutes; "Timer starten" starts it. The clock in the bar opens
// it without a time from the step.

const cook = '/recipe/yellow-pasta-cremefraiche/kochen';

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

  // From the top a quarter turn clockwise: 15 minutes.
  const box = (await dial.boundingBox())!;
  const cx = box.x + box.width / 2;
  const cy = box.y + box.height / 2;
  const r = box.width / 2 - 10;
  await page.mouse.move(cx, cy - r);
  await page.mouse.down();
  await page.mouse.move(cx + r * 0.7, cy - r * 0.7, { steps: 4 });
  await page.mouse.move(cx + r, cy, { steps: 4 });
  await page.mouse.up();
  await expect(dial).toHaveAttribute('aria-valuetext', '15:00');
  await expectNoHorizontalScroll(page);

  await page.getByRole('button', { name: 'Timer starten' }).click();
  await expect(page.getByRole('slider')).toHaveCount(0);
  await expect(page.locator('[data-hero-left]')).toHaveText(/^1[45]:\d{2}$/);
  await expect(page.locator('[data-hero-ends]')).toHaveText(/^endet um \d{2}:\d{2}$/);
  await page.getByRole('button', { name: 'Zum Schritt' }).click();
  await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(1);
  await expect(page.locator('[data-cook-timers] .cook-timer__label')).toHaveText(/15 Min\./);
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
