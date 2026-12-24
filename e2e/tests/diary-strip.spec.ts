import { test, expect, expectNoHorizontalScroll, householdDay } from './fixtures';
import { ownPerson } from './diary-person';

// The diary's day strip: the last seven days, also with entries on one day only
// (docs/design/README.md, "Diary day strip"). A person of its own.
test('Diary: the strip shows the last seven days, a day with entries leads to them', async ({ page, hasTouch }, testInfo) => {
  const { personId, post } = await ownPerson(page, `Leiste ${testInfo.project.name}`);
  const strip = page.getByRole('navigation', { name: 'Tage im Tagebuch' });
  const days = strip.locator('.plan-strip__day');
  try {
    await page.goto(`/diary?person=${personId}`);
    await expect(days).toHaveCount(7);
    await expect(days.last()).toHaveAttribute('aria-current', 'date');
    await expect(strip.getByRole('link')).toHaveCount(0);

    await post('/diary/symptoms', { personId, complaint: 'Headache', strength: '2', at: `${householdDay(3)}T12:00` });
    await page.goto(`/diary?person=${personId}`);
    await expect(days).toHaveCount(7);
    const day = days.nth(3);
    await expect(day.locator('.diary-strip__mark')).toHaveCount(1);
    await expect(strip.locator('.diary-strip__mark')).toHaveCount(1);
    await expectNoHorizontalScroll(page);

    const target = page.locator(`#${(await day.getAttribute('href'))!.split('#')[1]}`);
    await (hasTouch ? day.tap() : day.click());
    await expect(page).toHaveURL(new RegExp(`/diary\\?person=${personId}#diary-day-\\d+$`));
    await expect(target).toBeInViewport();
  } finally {
    await post('/profile/delete', { id: personId });
  }
});
