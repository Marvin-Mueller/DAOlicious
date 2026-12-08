import { test, expect, expectNoHorizontalScroll } from './fixtures';
import { ownPerson } from './diary-person';

// Choosing what goes into the doctor report (docs/features/doctor-report.md, wish 29b): "Inhalt" opens a sheet,
// notes are off by default, switching them on and "Übernehmen" puts them into the report
// and the footer line says so. A person of its own, so the demo diary stays as it was.

test('Report: notes go in only when switched on in the contents sheet', async ({ page, hasTouch }, testInfo) => {
  const tap = async (locator: import('@playwright/test').Locator) => (hasTouch ? locator.tap() : locator.click());
  const errors: string[] = [];
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()); });
  const { personId, post } = await ownPerson(page, `Parts ${testInfo.project.name}`);
  try {
    await post('/tagebuch/beschwerden', { personId, complaint: 'Headache', strength: '2', note: 'Notiz fürs Testen' });
    await page.goto(`/tagebuch/bericht?person=${personId}&wochen=2`);
    await expect(page.getByText('Notiz fürs Testen')).toHaveCount(0);
    await expect(page.getByTestId('report-footer')).toContainText('Weggelassen: Nährwerte, Notizen.');

    await tap(page.getByTestId('report-parts-open'));
    const sheet = page.locator('#report-parts-sheet');
    await expect(sheet).toBeVisible();
    await expectNoHorizontalScroll(page);
    const notes = sheet.getByRole('switch', { name: /Notizen/ });
    await expect(notes).not.toBeChecked();
    await tap(notes);
    await expect(notes).toBeChecked();
    await tap(page.getByTestId('report-parts-apply'));

    await expect(page).toHaveURL(/teile=.*notizen/);
    await expect(sheet).toBeHidden();
    await expect(page.getByText('Notiz fürs Testen')).toBeVisible();
    await expect(page.getByTestId('report-footer')).toContainText('Weggelassen: Nährwerte.');
    // The period links keep the choice.
    await expect(page.getByRole('link', { name: '4 Wochen' })).toHaveAttribute('href', /teile=.*notizen/);
    expect(errors).toEqual([]);
  } finally {
    await post('/profile/loeschen', { id: personId });
  }
});
