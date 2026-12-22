import { inflateSync } from 'node:zlib';
import type { Page } from '@playwright/test';

type Matrix = [number, number, number, number, number, number];

const times = (m: Matrix, n: Matrix): Matrix => [
  m[0] * n[0] + m[1] * n[2], m[0] * n[1] + m[1] * n[3],
  m[2] * n[0] + m[3] * n[2], m[2] * n[1] + m[3] * n[3],
  m[4] * n[0] + m[5] * n[2] + n[4], m[4] * n[1] + m[5] * n[3] + n[5],
];

/**
 * How far below the top edge the first line of text stands on each A4 page of a PDF made by
 * Chromium, in millimetres to its baseline. Reads only the operators Chromium writes: enough to
 * see a page whose text starts at the paper's edge, which the page's own layout does not show.
 */
export function firstLines(pdf: Buffer): number[] {
  const raw = pdf.toString('latin1');
  const pages: number[] = [];
  for (const match of raw.matchAll(/stream\r?\n/g)) {
    const start = match.index + match[0].length;
    if (raw.slice(match.index - 3, match.index) === 'end') continue;
    let text: string;
    try {
      text = inflateSync(pdf.subarray(start, raw.indexOf('endstream', start))).toString('latin1');
    } catch {
      continue; // a picture or a font
    }
    if (!/\bBT\b/.test(text)) continue;
    let now: Matrix = [1, 0, 0, 1, 0, 0];
    const kept: Matrix[] = [];
    let top = Infinity;
    for (const [, numbers, operator] of text.matchAll(/((?:-?[\d.]+\s+){6})(cm|Tm)\b|\b([qQ])\b/g).map(m => [m[0], m[1], m[2] ?? m[3]])) {
      if (operator === 'q') kept.push(now);
      else if (operator === 'Q') now = kept.pop() ?? now;
      else {
        const matrix = times(numbers.trim().split(/\s+/).map(Number) as Matrix, now);
        if (operator === 'cm') now = matrix;
        else top = Math.min(top, 842 - matrix[5]);
      }
    }
    pages.push(top * 25.4 / 72);
  }
  return pages;
}

/** Repeats the rows of a list on the page, so that its sheet runs over onto a next one. */
export const repeatRows = (page: Page, list: string, times: number): Promise<void> =>
  page.locator(list).first().evaluate((el, n) => {
    const rows = [...el.children];
    for (let i = 0; i < n; i++) el.append(...rows.map(row => row.cloneNode(true)));
  }, times);
