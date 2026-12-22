// The DAOlicious mark (a bowl with a spoon, together a small "d") and every icon made from it.
// This file is the only source of the shape and the brand colours (ADR 0087); run
// scripts/icons.sh after a change and commit what it writes. BrandLink.razor carries the
// same three shapes inline (MARK_PATHS below).
//   NODE_PATH=$(npm root -g) node scripts/icons/brand.cjs
'use strict';

const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright');

const root = path.resolve(__dirname, '..', '..');

// Brand colours: the deep tone of the blueberry accent (tokens.css) and the app's paper.
const DEEP = '#2E3170';
const DEEP_TOP = '#3D418C';
const DEEP_BOTTOM = '#24275C';
const PAPER = '#FAF7F2';
const INSIDE = '#DCD3C6';

// The mark on a 64 grid: the bowl's inside, the spoon's handle and the bowl.
const INSIDE_ELLIPSE = { cx: 32, cy: 32, rx: 23, ry: 5.2 };
const HANDLE = 'M37.53 30.1 L44.03 8.6 A3.1 3.1 0 0 1 49.97 10.4 L43.47 31.9 A3.1 3.1 0 0 1 37.53 30.1 Z';
const BOWL = 'M9 32 C9 45.5 19 55 32 55 C45 55 55 45.5 55 32 C55 34.9 44.7 37.2 32 37.2 C19.3 37.2 9 34.9 9 32 Z';
const RADIUS = 14.3; // corner radius on the 64 grid (22 %, the iOS icon shape)

const ellipse = (fill, extra = '') =>
  `<ellipse cx="${INSIDE_ELLIPSE.cx}" cy="${INSIDE_ELLIPSE.cy}" rx="${INSIDE_ELLIPSE.rx}" ry="${INSIDE_ELLIPSE.ry}" fill="${fill}"${extra}/>`;

/** Flat mark in the paper colour on the deep ground. */
function flat({ rounded, scale = 1 }) {
  const ground = rounded ? `<rect width="64" height="64" rx="${RADIUS}" fill="${DEEP}"/>` : `<rect width="64" height="64" fill="${DEEP}"/>`;
  return svg(`${ground}${glyph(scale, `${ellipse(INSIDE)}<path d="${HANDLE}" fill="${PAPER}"/><path d="${BOWL}" fill="${PAPER}"/>`)}`);
}

/** The app icon: the same mark with a soft gradient, a rim highlight and a shadow. */
function depth({ rounded, scale = 1 }) {
  const ground = rounded ? `<rect width="64" height="64" rx="${RADIUS}" fill="url(#ground)"/>` : `<rect width="64" height="64" fill="url(#ground)"/>`;
  const defs = `<defs>
<linearGradient id="ground" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="${DEEP_TOP}"/><stop offset="1" stop-color="${DEEP_BOTTOM}"/></linearGradient>
<linearGradient id="bowl" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFBF4"/><stop offset="1" stop-color="#E3D8C8"/></linearGradient>
<linearGradient id="inside" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#C9BEAE"/><stop offset="1" stop-color="#E4DCCF"/></linearGradient>
<linearGradient id="handle" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#FFFBF4"/><stop offset="1" stop-color="#E6DCCD"/></linearGradient>
<filter id="soft" x="-20%" y="-20%" width="140%" height="160%"><feGaussianBlur stdDeviation="1.6"/></filter>
</defs>`;
  const body = `<ellipse cx="32" cy="56.5" rx="18" ry="2.6" fill="#11132E" opacity="0.55" filter="url(#soft)"/>`
    + ellipse('url(#inside)')
    + `<path d="${HANDLE}" fill="url(#handle)"/><path d="${BOWL}" fill="url(#bowl)"/>`
    + `<path d="M13 38.5 C15.5 45 21 49.5 27 51" stroke="#FFFFFF" stroke-width="1.6" stroke-linecap="round" fill="none" opacity="0.8"/>`;
  return svg(`${defs}${ground}${glyph(scale, body)}`);
}

/** The mark alone in one colour (splash screen, native foreground layer). */
function mark(fill, insideOpacity = 0.45) {
  return svg(`${ellipse(fill, ` fill-opacity="${insideOpacity}"`)}<path d="${HANDLE}" fill="${fill}"/><path d="${BOWL}" fill="${fill}"/>`);
}

const glyph = (scale, inner) => scale === 1 ? inner
  : `<g transform="translate(${32 - 32 * scale} ${32 - 32 * scale}) scale(${scale})">${inner}</g>`;
const svg = (inner) => `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">${inner}</svg>\n`;

const out = (rel) => path.join(root, rel);

// Vector files, written as they are.
const vectors = {
  'src/DAOlicious.Web/wwwroot/favicon.svg': flat({ rounded: true }),
  'src/DAOlicious.App/Resources/AppIcon/appicon.svg': svg(`<rect width="64" height="64" fill="${DEEP}"/>`),
  'src/DAOlicious.App/Resources/AppIcon/appiconfg.svg': svg(glyph(0.62, `${ellipse(INSIDE)}<path d="${HANDLE}" fill="${PAPER}"/><path d="${BOWL}" fill="${PAPER}"/>`)),
  'src/DAOlicious.App/Resources/Splash/splash.svg': mark(DEEP),
};

// Pictures: [file, size, svg]. Rounded ones keep transparent corners; apple-touch and
// maskable are full squares, because iOS and Android cut the shape themselves.
const pictures = [
  ['src/DAOlicious.Web/wwwroot/favicon.png', 128, flat({ rounded: true })],
  ['src/DAOlicious.Web/wwwroot/icons/apple-touch-icon.png', 180, depth({ rounded: false })],
  ['src/DAOlicious.Web/wwwroot/icons/icon-192.png', 192, depth({ rounded: true })],
  ['src/DAOlicious.Web/wwwroot/icons/icon-512.png', 512, depth({ rounded: true })],
  ['src/DAOlicious.Web/wwwroot/icons/icon-maskable-512.png', 512, depth({ rounded: false, scale: 0.8 })],
  ['extension/icons/icon16.png', 16, flat({ rounded: true })],
  ['extension/icons/icon32.png', 32, flat({ rounded: true })],
  ['extension/icons/icon48.png', 48, depth({ rounded: true })],
  ['extension/icons/icon128.png', 128, depth({ rounded: true })],
  // watchOS cuts a circle out of the square.
  ['native/apple/Watch/DAOliciousWatch/Assets.xcassets/AppIcon.appiconset/icon-1024.png', 1024, depth({ rounded: false, scale: 0.8 })],
  ['docs/assets/logo.png', 160, depth({ rounded: true })],
];

(async () => {
  for (const [rel, text] of Object.entries(vectors)) fs.writeFileSync(out(rel), text);
  const browser = await chromium.launch();
  const page = await browser.newPage({ deviceScaleFactor: 1 });
  for (const [rel, size, text] of pictures) {
    await page.setViewportSize({ width: size, height: size });
    await page.setContent(`<html><body style="margin:0;background:transparent">${text.replace('<svg ', `<svg width="${size}" height="${size}" style="display:block" `)}</body></html>`);
    await page.screenshot({ path: out(rel), omitBackground: true, clip: { x: 0, y: 0, width: size, height: size } });
  }
  await browser.close();
})();
