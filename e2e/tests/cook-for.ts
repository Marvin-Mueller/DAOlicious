import { test, type Page } from '@playwright/test';

// Cooks for the demo person only: other specs add people to the shared household meanwhile,
// and "everyone together" would count them.
export const cookForStandard = (page: Page) =>
  page.context().addCookies([{ name: 'dao-fuer', value: 'standard', url: test.info().project.use.baseURL! }]);
