import { test, expect } from './fixtures';
import type { Page } from '@playwright/test';

// Sheets are the prototype's thin glass (css/glass.css, docs/design/README.md "Glass"): the page
// shows through, and every text colour on them still keeps WCAG AA over any page behind.
// A toast with an action is a glass pill that says by its icon what kind of message it is.

const ACCENTS = ['', 'sage', 'plum', 'beetroot'];
const TEXTS = ['--color-text', '--color-text-2', '--color-accent', '--color-ok', '--color-warn', '--color-stop'];
const BEHIND = ['#000', '#fff', '#00f', '#0f0', '#ff0', '#f00'];

type Rgb = [number, number, number];
const luminance = (rgb: Rgb) => {
  const [r, g, b] = rgb.map(v => v / 255).map(v => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
};
const contrast = (a: number, b: number) => (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);

async function openSheet(page: Page) {
  await page.goto('/recipes');
  await page.locator('.audience__pill').first().click();
  const sheet = page.locator('#audience-label-guest');
  await expect(sheet).toBeVisible();
  await expect.poll(() => sheet.evaluate(el => el.getAnimations().length)).toBe(0);
  return sheet;
}

/** The darkest and the lightest spot of the empty sheet, as painted. */
async function painted(page: Page, clip: { x: number; y: number; width: number; height: number }): Promise<[number, number]> {
  // The whole screen, cut here: a clipped screenshot moves the blur's edge effect to the clip.
  const png = (await page.screenshot()).toString('base64');
  const [dark, light] = await page.evaluate(async ([data, cut]) => {
    const image = new Image();
    image.src = `data:image/png;base64,${data}`;
    await image.decode();
    const scale = image.width / innerWidth;
    const context = new OffscreenCanvas(image.width, image.height).getContext('2d')!;
    context.drawImage(image, 0, 0);
    const [x, y, width, height] = [cut.x, cut.y, cut.width, cut.height].map(v => Math.round(v * scale));
    const pixels = context.getImageData(x, y, width, height).data;
    let [low, high] = [[255, 255, 255], [0, 0, 0]];
    const weight = (c: ArrayLike<number>) => 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2];
    for (let i = 0; i < pixels.length; i += 4) {
      const pixel = [pixels[i], pixels[i + 1], pixels[i + 2]];
      if (weight(pixel) < weight(low)) low = pixel;
      if (weight(pixel) > weight(high)) high = pixel;
    }
    return [low, high];
  }, [png, clip] as const);
  return [luminance(dark as Rgb), luminance(light as Rgb)];
}

for (const scheme of ['light', 'dark'] as const) {
  test(`Text on a sheet keeps AA over any page behind it, which shines through (${scheme})`, async ({ page }) => {
    await page.emulateMedia({ colorScheme: scheme, reducedMotion: 'reduce' });
    const sheet = await openSheet(page);
    expect(await sheet.evaluate(el => {
      const style = getComputedStyle(el);
      return [style.backgroundColor, style.borderTopLeftRadius];
    })).toEqual([scheme === 'light' ? 'rgba(250, 247, 242, 0.62)' : 'rgba(34, 31, 27, 0.58)', '38px']);

    const texts = await page.evaluate(([accents, tokens]) => {
      const probe = document.body.appendChild(document.createElement('i'));
      const root = document.documentElement;
      const before = root.getAttribute('data-accent');
      const found = accents.flatMap(accent => {
        if (accent) root.setAttribute('data-accent', accent); else root.removeAttribute('data-accent');
        return tokens.map(token => {
          probe.style.color = `var(${token})`;
          return { name: `${token} ${accent}`, rgb: getComputedStyle(probe).color.match(/\d+/g)!.slice(0, 3).map(Number) };
        });
      });
      if (before) root.setAttribute('data-accent', before); else root.removeAttribute('data-accent');
      probe.remove();
      return found;
    }, [ACCENTS, TEXTS]);

    // Only the glass itself, over one colour that fills the page.
    await page.addStyleTag({ content: '.sheet > *, .sheet::before { visibility: hidden !important; } #behind { position: fixed; inset: 0; z-index: 9999; }' });
    await page.evaluate(() => { document.body.appendChild(document.createElement('div')).id = 'behind'; });
    // Inside the padding and clear of the lit rim. Chromium's blur also lets a little of the unfiltered
    // page through along the right and bottom screen edge (at 2x and more, with any blur), so EDGE stays out.
    const EDGE = 36;
    const box = (await sheet.boundingBox())!;
    const clip = { x: box.x + EDGE, y: box.y + 20, width: box.width - 2 * EDGE, height: box.height - 20 - EDGE };
    const tones: number[] = [];
    for (const colour of BEHIND) {
      await page.locator('#behind').evaluate((el, value) => { el.style.background = value; }, colour);
      const range = await painted(page, clip);
      tones.push(range[0]);
      for (const { name, rgb } of texts) {
        const ratio = Math.min(...range.map(tone => contrast(tone, luminance(rgb as Rgb))));
        expect(ratio, `${name} on a ${scheme} sheet over ${colour}`).toBeGreaterThanOrEqual(4.5);
      }
    }
    // Glass, not paint: black and white behind it do not look the same.
    expect(contrast(tones[0], tones[1])).toBeGreaterThan(1.15);
  });
}

test('Asking for more contrast makes sheets solid', async ({ page }) => {
  await page.emulateMedia({ contrast: 'more', reducedMotion: 'reduce' });
  const sheet = await openSheet(page);
  const [background, filter, paper] = await sheet.evaluate(el => {
    const style = getComputedStyle(el);
    return [style.backgroundColor, style.backdropFilter, getComputedStyle(document.body).backgroundColor];
  });
  expect(background).toBe(paper);
  expect(filter).toBe('none');
});

test('A toast with an action is a glass pill with its kind on the icon, one without stays opaque', async ({ page }) => {
  await page.goto('/recipes');
  await page.evaluate(() => {
    const icon = document.querySelector<HTMLTemplateElement>('#dao-texts > template[data-icon="check"]')!.innerHTML;
    for (const kind of ['success', 'warn', 'error']) {
      document.querySelector('main')!.insertAdjacentHTML('beforeend',
        `<div class="notice notice--${kind} notice--toast" id="with-${kind}">${icon}<div class="notice__body"><span>Gelöscht</span>
           <form class="notice__action"><button type="button" class="btn btn--quiet">Rückgängig</button></form></div></div>
         <div class="notice notice--${kind} notice--toast" id="without-${kind}">${icon}<div class="notice__body">Gelöscht</div></div>`);
    }
  });
  const look = (id: string) => page.locator(`#${id}`).evaluate(el => {
    const [toast, chip] = [getComputedStyle(el), getComputedStyle(el.querySelector('.notice__icon')!)];
    return { filter: toast.backdropFilter, text: toast.color, height: el.offsetHeight, chip: chip.backgroundColor, icon: chip.color };
  });
  const text = await page.evaluate(() => getComputedStyle(document.body).color);
  const chips = new Set<string>();
  for (const kind of ['success', 'warn', 'error']) {
    const glass = await look(`with-${kind}`);
    expect(glass.filter).toContain('blur');
    expect(glass.text).toBe(text);
    expect(glass.icon).not.toBe(text);
    expect(glass.height).toBeLessThan(60);
    chips.add(glass.chip);
    expect((await look(`without-${kind}`)).filter).toBe('none');
  }
  expect(chips.size).toBe(3);
});
