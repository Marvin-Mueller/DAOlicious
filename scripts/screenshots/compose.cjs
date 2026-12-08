// Frames raw screenshots for the README: phones and a browser window on a transparent
// background (fits GitHub light and dark), plus the 1280 × 640 social preview. Layout is
// plain HTML rendered by Playwright on the app's origin, so the app's own fonts load.
'use strict';

const fs = require('node:fs');
const path = require('node:path');

const FRAME = { light: '#3A352E', dark: '#4A443B' };
const TAGLINE = 'Recipes, planning and shopping for people with food intolerances.';
const SUBLINE = 'Rated per person, and every verdict shows why and what to swap.';

const img = (png) => `data:image/png;base64,${png.toString('base64')}`;

function phone(png, theme, width) {
  const r = Math.round(width * 0.12);
  return `<div style="display:inline-block;padding:${Math.round(width * 0.028)}px;border-radius:${r}px;
    background:${FRAME[theme]};line-height:0"><img src="${img(png)}" style="width:${width}px;
    border-radius:${r - 10}px"></div>`;
}

function browserWindow(png, theme, width) {
  const bar = theme === 'dark' ? '#2A2723' : '#E9E3D8';
  const dots = ['#E0695B', '#E5B84B', '#61B865'].map((c) =>
    `<span style="display:inline-block;width:12px;height:12px;border-radius:6px;background:${c};margin-right:8px"></span>`).join('');
  return `<div style="display:inline-block;border-radius:14px;overflow:hidden;background:${bar};line-height:0;
    box-shadow:0 0 0 1px rgba(0,0,0,.18)"><div style="height:36px;line-height:36px;padding-left:16px">${dots}</div>
    <img src="${img(png)}" style="width:${width}px"></div>`;
}

async function render(page, base, html, file, size) {
  await page.route(`${base}/__compose`, (route) => route.fulfill({
    contentType: 'text/html',
    body: `<!doctype html><html><head><link rel="stylesheet" href="/css/tokens.css">
      <style>html,body{margin:0;background:transparent}</style></head><body>${html}</body></html>`,
  }));
  await page.setViewportSize(size);
  await page.goto(`${base}/__compose`);
  await page.evaluate(() => document.fonts.ready);
  await page.locator('body > *').first().screenshot({ path: file, omitBackground: true });
  await page.unroute(`${base}/__compose`);
}

async function all(browser, base, shots, out, names) {
  // Hero and social preview are large already; gallery images get 2x for sharp phones.
  const context = await browser.newContext({ deviceScaleFactor: 1 });
  const page = await context.newPage();
  const sharpContext = await browser.newContext({ deviceScaleFactor: 2 });
  const sharp = await sharpContext.newPage();
  const row = (items) => `<div style="display:inline-flex;gap:48px;padding:4px">${items.join('')}</div>`;

  await render(page, base, row([
    phone(shots['recipes-light'], 'light', 440), phone(shots['recipe-light'], 'light', 440),
    phone(shots['recipes-dark'], 'dark', 440), phone(shots['recipe-dark'], 'dark', 440),
  ]), path.join(out, 'screenshots.png'), { width: 2100, height: 1100 });

  for (const name of names) {
    for (const theme of ['light', 'dark']) {
      await render(sharp, base, row([phone(shots[`${name}-${theme}`], theme, 300)]),
        path.join(out, 'screens', `${name}-${theme}.png`), { width: 400, height: 720 });
    }
  }
  for (const theme of ['light', 'dark']) {
    await render(page, base, `<div style="display:inline-block;padding:4px">${browserWindow(shots[`desktop-${theme}`], theme, 1200)}</div>`,
      path.join(out, `desktop-${theme}.png`), { width: 1260, height: 860 });
  }

  const logo = fs.readFileSync(path.join(out, 'logo.png'));
  const dot = (color, text) => `<span style="margin-right:28px"><span style="display:inline-block;width:14px;height:14px;
    border-radius:7px;background:var(${color});margin-right:10px"></span><span style="color:var(${color})">${text}</span></span>`;
  await render(page, base, `<div style="width:1280px;height:640px;position:relative;overflow:hidden;background:var(--color-bg);
      font-family:var(--font-body);color:var(--color-text)">
    <div style="position:absolute;left:80px;top:150px;width:520px">
      <div style="display:flex;align-items:center;gap:22px"><img src="${img(logo)}" style="width:84px;height:84px">
        <span style="font-family:var(--font-display);font-weight:600;font-size:62px">DAOlicious</span></div>
      <p style="font-size:30px;line-height:1.3;margin:44px 0 18px">${TAGLINE}</p>
      <p style="font-size:22px;line-height:1.4;color:var(--color-text-2);margin:0 0 34px">${SUBLINE}</p>
      <div style="font-size:22px">${dot('--color-ok', 'Suits')}${dot('--color-warn', 'With changes')}${dot('--color-stop', "Doesn't suit")}</div>
    </div>
    <div style="position:absolute;left:640px;top:56px">${phone(shots['recipes-light'], 'light', 290)}</div>
    <div style="position:absolute;left:960px;top:126px">${phone(shots['week-dark'], 'dark', 290)}</div>
  </div>`, path.join(out, 'social-preview.png'), { width: 1280, height: 640 });

  await context.close();
  await sharpContext.close();
}

module.exports = { all };
