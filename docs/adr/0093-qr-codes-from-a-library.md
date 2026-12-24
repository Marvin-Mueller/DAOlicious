# 0093. QR codes on paper come from a library (QRCoder)

- Status: accepted
- Date: 2026-12-24

## Context
A cookbook to give away leaves out the steps of recipes that belong to others and leads to them
instead ([features/printed-cookbook.md](../features/printed-cookbook.md)). On paper that takes a
QR code. The web app had no NuGet package of its own so far. Writing an encoder (error correction,
masks, versions) is a few hundred lines that a phone camera either reads or does not.

## Decision
- `QRCoder` (MIT, no dependencies of its own) encodes the address on the server. Only its module
  matrix is used; `PaperQr` turns it into one SVG path, so nothing of it reaches the browser and it
  prints sharp at any size.
- An online QR service is out: it would learn which recipes a household keeps.

## Consequences
- One package to keep current; Dependabot covers it like the other NuGet packages.
- `PaperQr` is the only place that knows the library, so it can be replaced there.
