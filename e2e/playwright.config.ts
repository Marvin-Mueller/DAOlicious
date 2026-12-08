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
  projects: [
    { name: 'handy', testIgnore: fresh, use: { ...devices['Pixel 7'], channel, launchOptions } },
    { name: 'desktop', testIgnore: fresh, use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 }, channel, launchOptions } },
    { name: 'handy-fresh', testMatch: fresh, use: { ...devices['Pixel 7'], baseURL: freshURL, channel, launchOptions } },
  ],
});
