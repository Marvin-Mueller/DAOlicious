import { test, expect } from './fixtures';

// The Content Security Policy runs report-only first (src/DAOlicious.Web/Security/SecurityHeaders.cs).
// Each page here must load without a single violation, so the policy can be enforced later.
// The market map is left out: its tiles come from OpenStreetMap, which CI cannot rely on.
const pages = ['/', '/profile', '/einkauf', '/woche', '/import', '/datenschutz', '/entwicklung'];

for (const path of pages) {
  test(`No CSP violation on ${path}`, async ({ page }) => {
    await page.addInitScript(() => {
      (window as unknown as { cspViolations: string[] }).cspViolations = [];
      document.addEventListener('securitypolicyviolation', e => {
        (window as unknown as { cspViolations: string[] }).cspViolations
          .push(`${e.effectiveDirective} ${e.blockedURI}`);
      });
    });

    const response = await page.goto(path);
    expect(response?.headers()['content-security-policy-report-only']).toContain("default-src 'self'");
    expect(response?.headers()['x-frame-options']).toBe('DENY');
    await page.waitForTimeout(500);

    // A recipe page too, reached by tapping like a person (enhanced navigation).
    if (path === '/') {
      await page.locator('a[href^="/recipe/"]').first().click();
      await expect(page).toHaveURL(/\/recipe\//);
      await expect(page.locator('.verdict-panel')).toBeVisible();
      await page.waitForTimeout(500);
    }

    const violations = await page.evaluate(() => (window as unknown as { cspViolations: string[] }).cspViolations);
    expect(violations).toEqual([]);
  });
}
