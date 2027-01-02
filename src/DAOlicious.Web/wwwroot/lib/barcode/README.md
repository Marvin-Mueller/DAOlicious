# Barcode reader (vendored)

Fallback decoder for the product scanner on browsers without the native `BarcodeDetector`
(iOS Safari, Firefox), ADR 0032 item 8. Loaded by `js/pages/scan-worker.js` only when the scan sheet
opens; the WebAssembly file is served by the app itself, never from a CDN.

| File | Source | Licence |
|---|---|---|
| `zxing-reader.min.js` | `zxing-wasm` 3.1.8, `dist/iife/reader/index.js` | MIT (`LICENSE.txt`) |
| `zxing_reader.wasm` | `zxing-wasm` 3.1.8, `dist/reader/zxing_reader.wasm`, built from ZXing-C++ | MIT; ZXing-C++ is Apache 2.0 |

SHA-256 of the `.wasm`: `8451d7fe72f3d8e9ced56c7b6805e8bab88a0c218bfcd25c47c0a999e8188f3d`.
ZXing-C++ ships no `NOTICE` file (checked 2026-12-08), so there is none to carry here;
if a later version adds one, copy it next to `LICENSE.txt`.
To update: `npm pack zxing-wasm@<version>`, copy the two files, update this table.
