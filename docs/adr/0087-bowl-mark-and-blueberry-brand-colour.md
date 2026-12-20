# 0087. The bowl mark and blueberry as the one brand colour

- Status: accepted
- Date: 2026-12-19
- Extends: ADR 0085 (design "cookbook under glass"), accent colours in `docs/design/README.md`

## Context
The old mark, a cream "D" with a leaf-shaped counter on a green tile, read well down to
16 px but said "vegan, organic" rather than "cooking" or "suits me". The brand green was the
default accent sage (`#2F6B4A`), which is practically the traffic light's „Passt“
(`#2D6A43`, 1.02:1): a green button next to a green verdict looks like a verdict. The icons
had baked a third green (`#1F5132`), the native app a fourth (`#4E6B55`) and its own cream,
and the favicon carried white corners that showed on dark tabs. On 2026-12-19 the maintainer
compared seven colours and four marks (design canvas in the project thread) and chose.

## Decision
1. **Mark: a bowl with a spoon**, together a small "d". Its shapes live in one file,
   `scripts/icons/brand.cjs`; `scripts/icons.sh` writes the favicon (SVG and PNG), the PWA and
   apple-touch icons, the native app icon and splash, the extension icons and the README logo.
   In the UI the mark is `<BrandMark>` (one colour, `currentColor`), used by `<BrandLink>`.
2. **One brand colour: blueberry indigo**, in three tones: deep `#2E3170` for the icon
   ground, `#4A4FB0` for links and the one accented action, `#ADB1F2` in dark mode. Paper
   (`#FAF7F2`) is the second brand surface. No second brand hue: the traffic light stays the
   loudest colour.
3. **Blueberry is the default accent** and takes these tones; sage stays selectable, as do
   plum and beetroot. Without a cookie the app is blueberry; `data-accent="sage"` maps green.
4. **Flat source, depth in the app icon.** The mark is flat (favicon, top bar, one-colour
   uses). App icons add a soft gradient, a rim highlight and a shadow. No rendered 3D. The
   native app gets a background and a foreground layer, so iOS can draw its own dark, tinted
   and Liquid Glass variants (Icon Composer) without a second drawing.
5. **One icon for light and dark on the web.** A home-screen web clip cannot switch with the
   system theme and Safari ignores `prefers-color-scheme` inside SVG favicons, so the tile
   carries its own ground and works on both. In the app the mark follows the accent and theme.

## Consequences
- Blueberry is the farthest of the seven candidates from every traffic-light colour, also
  under red-green colour vision deficiency (OKLab distance about 19 to the nearest verdict
  colour, sage about 1).
- People who never chose an accent now see blueberry instead of sage.
- A change to the mark means editing `brand.cjs`, running `scripts/icons.sh` and copying the
  three shapes into `BrandMark.razor` and the extension's `traffic-light.ts`.

## Rejected alternatives
- **Keep green, neutral buttons only**: the logo and links would still share the verdict hue.
- **Terracotta / cocoa**: next to „Passt nicht“ and „Angepasst“; paprika was rejected on
  2026-12-07 for the same reason.
- **Aubergine, petrol, ink**: aubergine moves towards red under red-green deficiency, petrol
  towards the green verdict; ink is fine but colder than wanted.
- **A rendered 3D icon**: dated, blurs at small sizes, cannot be tinted or turned into glass.
- **A separate dark web icon**: no platform switches web-clip icons by theme.
