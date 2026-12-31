import { existsSync } from 'node:fs';
import { defineConfig, devices } from '@playwright/test';

// Core flows on a phone and a desktop viewport, against the demo app that
// scripts/e2e.sh starts (seeded demo DB, no site password).
// CI uses the Google Chrome preinstalled on the runner, so no browser download.
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:5241';
// A second household without favourite markets (scripts/e2e.sh), only for *.fresh.spec.ts:
// states the shared demo household never reaches, without racing the specs that use it.
const freshURL = process.env.E2E_FRESH_URL ?? 'http://localhost:5242';
const fresh = /.*\.fresh\.spec\.ts/;
// First-run specs (*.first-run.spec.ts) read the fresh household while it is still untouched:
// their project runs before handy-fresh (a dependency), so no fresh spec has planned or listed anything yet.
const firstRun = /.*\.first-run\.spec\.ts/;
// Specs that switch areas of the app on and off (ADR 0078) change the whole fresh household's
// tabs and pages: they run alone, after the first-run specs and before the fresh specs.
const areas = /.*\.areas\.spec\.ts/;
// Specs that count how often a page refreshes or what is loaded ahead, follow the household's numbers,
// or time taps and page changes:
// any write of another spec to the household refreshes the page and takes time too, so they run alone
// on the fresh household, one after the other, before the fresh specs. So does the spec that needs
// a shopping list with exactly one open line, the one whose saved market the others must not meet, and
// the scan, whose drafts look like those of the add-recipe specs.
// And the one that stores the recipe of the fixed model answer: leftover-draft expects it is not there.
// The add-recipe specs and the host's scan too: the ring and the message on the round button tell of every import of the household, one at a time.
// And the one whose person's photo shows on every page and is gone a moment later: a page another spec was
// loading then missed the picture. And the trip abroad: it needs a favourite market, which this household must not have.
// So does the list motion, which needs a pantry nobody else fills.
// And what is left of a cooked dish: it writes the dish into today's plan, in the evening as the dinner the vote needs free.
// And the history, whose undo leaves out what another spec changed meanwhile.
const alone = /(in-store|shopping-last-tick|live-pages|instant-pages|instant-prefetch|instant-budget|count-roll|list-motion|cook-together|scan-any|scan-keep|add-recipe|add-recipe-sure|host-scan|person-photo|pantry-cooked|shopping-abroad|history)\.fresh\.spec\.ts/;
// A new spec of this kind says so in its name (*.alone.fresh.spec.ts), then nobody has to touch the list above.
const aloneByName = /.*\.alone\.fresh\.spec\.ts/;
// Specs that plan and remove dishes in the shared week plan of the demo household. In parallel
// workers they removed or counted each other's dishes (flaky in CI), so they run one after
// the other in their own phone project; the other specs keep running in parallel beside them.
const sharedPlan = /(plan-cook-once|plan-leftovers|plan-move|plan-refresh|plan-remove|print-lists)\.spec\.ts/;
// Of those, the specs that are phone-only as a whole (print-lists also has a desktop test).
const phonePlanOnly = /(plan-cook-once|plan-leftovers|plan-move|plan-refresh|plan-remove)\.spec\.ts/;
// Claude cloud sessions have a preinstalled Chromium; use it so a newer
// @playwright/test does not need a browser download there.
const channel = process.env.CI ? 'chrome' : undefined;
const cloudChromium = '/opt/pw-browsers/chromium';
const launchOptions = !process.env.CI && existsSync(cloudChromium) ? { executablePath: cloudChromium } : {};

export default defineConfig({
  testDir: './tests',
  timeout: 30_000,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [['list'], ['github']] : 'list',
  use: {
    baseURL,
    locale: 'de-CH',
    trace: 'off',
    screenshot: 'only-on-failure',
  },
  // CI starts the projects by name: a new one belongs into .github/workflows/tests.yml too.
  projects: [
    { name: 'handy', testIgnore: [fresh, firstRun, areas, sharedPlan], use: { ...devices['Pixel 7'], channel, launchOptions } },
    { name: 'handy-plan', testMatch: sharedPlan, workers: 1, use: { ...devices['Pixel 7'], channel, launchOptions } },
    { name: 'desktop', testIgnore: [fresh, firstRun, areas, phonePlanOnly], use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 }, channel, launchOptions } },
    { name: 'handy-first-run', testMatch: firstRun, use: { ...devices['Pixel 7'], baseURL: freshURL, channel, launchOptions } },
    { name: 'handy-areas', testMatch: areas, dependencies: ['handy-first-run'], use: { ...devices['Pixel 7'], baseURL: freshURL, channel, launchOptions } },
    { name: 'handy-alone', testMatch: [alone, aloneByName], workers: 1, dependencies: ['handy-areas'], use: { ...devices['Pixel 7'], baseURL: freshURL, channel, launchOptions } },
    { name: 'handy-fresh', testMatch: fresh, testIgnore: [alone, aloneByName], dependencies: ['handy-alone'], use: { ...devices['Pixel 7'], baseURL: freshURL, channel, launchOptions } },
  ],
});
