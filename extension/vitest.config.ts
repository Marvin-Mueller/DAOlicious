import { defineConfig } from "vitest/config";

export default defineConfig({
  test: {
    // Run in Node environment — no browser/DOM needed for lib tests.
    // DOM tests (traffic-light.ts in T5) will use jsdom via per-test pragma.
    environment: "node",
    include: ["tests/**/*.test.ts", "src/**/*.test.ts"],
    globals: false,
  },
});
