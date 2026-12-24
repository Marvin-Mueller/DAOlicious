import type { Page } from '@playwright/test';

const blankTile = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=', 'base64');

/**
 * The market map loads its tiles from OpenStreetMap, which CI cannot rely on: answers every
 * tile request with a blank tile, so the page renders the same everywhere.
 */
export const blankMapTiles = (page: Page): Promise<void> =>
  page.route('https://tile.openstreetmap.org/**', route => route.fulfill({ status: 200, contentType: 'image/png', body: blankTile }));
