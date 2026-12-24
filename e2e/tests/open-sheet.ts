import { expect, type Page } from '@playwright/test';

/** The ids of every sheet and menu on the page, open or not (a form's own `id` can be its field of that name). */
export const popoverIds = (page: Page, selector = '[popover]'): Promise<string[]> =>
  page.evaluate(s => [...document.querySelectorAll<HTMLElement>(s)].flatMap(el => el.getAttribute('id') || []), selector);

/** Opens a sheet without its button, after the sheets around it (a substitute inside its "why" sheet). */
export async function openSheet(page: Page, id: string): Promise<void> {
  await page.evaluate(sheetId => {
    const chain: HTMLElement[] = [];
    for (let el = document.getElementById(sheetId); el; el = el.parentElement?.closest<HTMLElement>('[popover]') ?? null) chain.unshift(el);
    // A sheet inside a closed fold (verdict details, "Wie war's?") shows once the fold is open.
    for (let d = chain[0]?.closest('details'); d; d = d.parentElement?.closest('details') ?? null) d.open = true;
    chain.forEach(el => { if (!el.matches(':popover-open')) el.showPopover(); });
  }, id);
  await expect(page.locator(`#${id}`)).toBeVisible();
}

export const closeSheets = (page: Page): Promise<void> =>
  page.evaluate(() => document.querySelectorAll<HTMLElement>(':popover-open').forEach(el => el.hidePopover()));
