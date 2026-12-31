# Logos of the chains

## What it does
The market line and tiles on the shopping list show the chain's logo instead of its name. Without a
logo, or when the feature is off, the name stands there. Shut shows as the no-entry sign at the logo's lower
corner, clear of its letters; the logo itself stays as it is.

## Where it lives
- `MarketLogos` reads the folder `Daolicious:MarketLogosPath` once at the start: one `<chain>.svg` or
  `.png` per chain key (`edeka.svg`). No setting, no folder or no file: the name. `MarketLine.razor` draws it.
- The files are not in this repository. They are in the private repo `DAOlicious-data` with their
  source, licence note and checksum; the deploy copies them into the image (ADR 0016).
- They are served under `/market-logos`, behind the sign-in like every household page.
- No request goes to a chain or to the source of the file, so nobody learns where a household shops.

## Rules
- **Only while the installation is private.** The logos are trademarks. Every household invited to this
  installation sees them. Nothing switches them off by itself: before strangers can use the app, remove
  `Daolicious__MarketLogosPath` from `fly.toml`, or have the written permission of every chain shown
  ([public readiness](../plans/public-readiness.md)).
- Only to name the shop the household saved, small and unchanged: no recolouring, no fading, no cropping, not in
  screenshots, the README or the store entry, nothing that looks like a partnership. Dark mode shows
  them as they are; one that is too dark for it stands on a light plate there (`<chain>.plate.png`).
- Only when the market is known under the chain's name: "migrolino" is found with Migros but has its
  own logo, Aldi Nord is not Aldi Süd, and the Danish Netto is not Netto Marken-Discount.
- The chain's name stays for screen readers. With two markets of a chain in the household, what tells them
  apart stands beside the logo: the rest of the name ("Limmatplatz") or, without one, the street.

## Rejected alternatives
- **Loading them from Wikimedia Commons in the app:** its servers throttle cloud addresses, and a file
  can be changed there by anybody.
- **Drawing a circle in the chain's colour with its initial:** says less than the name.
