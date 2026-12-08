/**
 * build.mjs — esbuild entry-point for the DAOlicious browser extension.
 *
 * Bundles each extension entry-point into extension/dist/.
 * Entry-points from T4 (background.ts, options.ts) and T5
 * (content-detail.ts, content-list.ts) are listed here but may not exist yet.
 * Missing entry-points are SKIPPED with an informational message so this
 * script never fails due to T4/T5 files not existing during T3.
 *
 * Usage:
 *   node build.mjs           # single build
 *   node build.mjs --watch   # rebuild on file changes
 *
 * Output:  extension/dist/  (gitignored)
 *   background.js, content-detail.js, content-list.js, options.js
 *   manifest.json (copied verbatim)
 *   styles.css    (copied when present)
 */

import * as esbuild from "esbuild";
import { existsSync, mkdirSync, copyFileSync, cpSync } from "fs";
import { resolve, dirname } from "path";
import { fileURLToPath } from "url";

const __dirname = dirname(fileURLToPath(import.meta.url));

const SRC = resolve(__dirname, "src");
const DIST = resolve(__dirname, "dist");

// ---------------------------------------------------------------------------
// All extension entry-points. Files that do not yet exist are skipped.
// T3 provides lib/chefkoch-id.ts and lib/messages.ts — bundled implicitly
// as dependencies. The entry-points below are added by T4 and T5.
// ---------------------------------------------------------------------------

// IMPORTANT: the browser injects content scripts as CLASSIC scripts (no module
// context), so they must not contain `export` and have to be bundled as IIFE.
// The source files export their init functions for the unit tests; in ESM
// format that `export` ends up in the bundle → SyntaxError
// ("Unexpected keyword 'export'") and the script does not load at all.
//
// The background (manifest "type":"module") and options.js (loaded in
// options.html via <script type="module">) are real modules → ESM.

/** ESM bundles: module service worker + options page. */
const ESM_ENTRY_POINTS = {
  "background.js": "background.ts",
  "options.js": "options.ts",
};

/** IIFE bundles: content scripts (injected as classic scripts, no export allowed). */
const IIFE_ENTRY_POINTS = {
  "content-detail.js": "content-detail.ts",
  "content-list.js": "content-list.ts",
  "content-portal-list.js": "content-portal-list.ts",
  "content-localhost.js": "content-localhost.ts",
};

const watch = process.argv.includes("--watch");

// Ensure dist/ exists
mkdirSync(DIST, { recursive: true });

/** Resolve a name→source map to esbuild entry objects, skipping missing files. */
function resolveEntries(map) {
  const entries = [];
  for (const [outFile, srcFile] of Object.entries(map)) {
    const fullPath = resolve(SRC, srcFile);
    if (existsSync(fullPath)) {
      entries.push({ in: fullPath, out: outFile.replace(/\.js$/, "") });
    } else {
      console.info(`[build] Skipping ${srcFile} — source not present.`);
    }
  }
  return entries;
}

const esmEntries = resolveEntries(ESM_ENTRY_POINTS);
const iifeEntries = resolveEntries(IIFE_ENTRY_POINTS);

// ---------------------------------------------------------------------------
// Copy static assets (manifest.json, styles.css) to dist/
// ---------------------------------------------------------------------------

const STATIC_ASSETS = [
  { src: resolve(__dirname, "manifest.json"), dest: resolve(DIST, "manifest.json") },
  { src: resolve(SRC, "styles.css"), dest: resolve(DIST, "styles.css") },
  // T4 puts options.html in src/; it is copied to dist/ (MV3: static page)
  { src: resolve(SRC, "options.html"), dest: resolve(DIST, "options.html") },
];

for (const { src, dest } of STATIC_ASSETS) {
  if (existsSync(src)) {
    copyFileSync(src, dest);
    console.info(`[build] Copied ${src.replace(__dirname + "/", "")} → dist/`);
  } else {
    console.info(
      `[build] Skipping ${src.replace(__dirname + "/", "")} — not yet present.`
    );
  }
}

// Copy the icons/ directory verbatim — manifest.json references icons/icon*.png,
// and the Safari converter derives the app icon from these entries.
const ICONS_SRC = resolve(__dirname, "icons");
if (existsSync(ICONS_SRC)) {
  cpSync(ICONS_SRC, resolve(DIST, "icons"), { recursive: true });
  console.info("[build] Copied icons/ → dist/icons/");
} else {
  console.info("[build] Skipping icons/ — directory not present.");
}

// ---------------------------------------------------------------------------
// esbuild — skip if no entry-points exist yet
// ---------------------------------------------------------------------------

if (esmEntries.length === 0 && iifeEntries.length === 0) {
  console.info("[build] No entry-points to compile yet. dist/ prepared with static assets.");
  process.exit(0);
}

/** Shared esbuild options; only `entryPoints` and `format` differ per pass. */
const baseOptions = {
  bundle: true,
  outdir: DIST,
  // Chromium MV3 requires ES2020+ for top-level await in service workers
  target: ["chrome109", "firefox128"],
  external: [],
  sourcemap: watch ? "inline" : false,
  minify: !watch,
  logLevel: "info",
};

/** One build config per format pass (skips empty passes). */
const passes = [
  { format: "esm", entryPoints: esmEntries },
  { format: "iife", entryPoints: iifeEntries },
].filter((p) => p.entryPoints.length > 0);

if (watch) {
  for (const pass of passes) {
    const ctx = await esbuild.context({ ...baseOptions, ...pass });
    await ctx.watch();
  }
  console.info("[build] Watching for changes… (Ctrl-C to stop)");
} else {
  for (const pass of passes) {
    await esbuild.build({ ...baseOptions, ...pass });
  }
  console.info("[build] Build complete.");
}
