import { test, expect } from './fixtures';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const budget = JSON.parse(readFileSync(join(__dirname, '..', 'perf-budget.json'), 'utf8')) as { files: number; lcpMs: number; cls: number };

// Performance budget per core page on the phone (audit, chapter 6): how many CSS
// and JS files a cold load fetches, Largest Contentful Paint and Cumulative Layout Shift
// ("no layout jumps", principles item 5). The numbers live in e2e/perf-budget.json and only
// ever go down; the scorecard (scripts/scorecard.py) shows the live count.

const pages = ['/', '/recipes', '/week', '/shopping', '/diary', '/recipe/yellow-kartoffelstock'];

for (const path of pages) {
  test(`Budget: ${path} stays within CSS/JS files, LCP and CLS`, async ({ page }, info) => {
    test.skip(info.project.name !== 'handy', 'phone run only');
    const files = new Set<string>();
    page.on('request', r => {
      if (['stylesheet', 'script'].includes(r.resourceType())) files.add(r.url().split('?')[0]);
    });
    await page.goto(path, { waitUntil: 'load' });
    const { lcp, cls } = await page.evaluate(() => new Promise<{ lcp: number; cls: number }>(resolve => {
      let lcp = 0;
      let cls = 0;
      new PerformanceObserver(list => {
        for (const e of list.getEntries()) lcp = Math.max(lcp, e.startTime);
      }).observe({ type: 'largest-contentful-paint', buffered: true });
      new PerformanceObserver(list => {
        for (const e of list.getEntries() as (PerformanceEntry & { value: number; hadRecentInput: boolean })[]) {
          if (!e.hadRecentInput) cls += e.value;
        }
      }).observe({ type: 'layout-shift', buffered: true });
      setTimeout(() => resolve({ lcp, cls }), 1500);
    }));
    info.annotations.push({ type: 'perf', description: `${files.size} files, LCP ${Math.round(lcp)} ms, CLS ${cls.toFixed(3)}` });
    console.log(`perf ${path}: ${files.size} files, LCP ${Math.round(lcp)} ms, CLS ${cls.toFixed(3)}`);
    expect(files.size, `CSS/JS files on ${path}`).toBeLessThanOrEqual(budget.files);
    expect(lcp, `LCP on ${path} (ms)`).toBeLessThanOrEqual(budget.lcpMs);
    expect(cls, `CLS on ${path}`).toBeLessThanOrEqual(budget.cls);
  });
}
