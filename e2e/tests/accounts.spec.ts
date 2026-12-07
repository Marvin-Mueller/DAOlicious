import { test, expect, expectNoHorizontalScroll } from './fixtures';

// Accounts with passkeys (ADR 0015): invitation → passkey → signed in → sign out → sign in.
// A virtual authenticator (Chrome DevTools protocol) stands in for Face ID / fingerprint.
test('Invitation creates an account with a passkey that signs in again', async ({ page, browser }) => {
  await page.goto('/profile#zugang');
  await page.locator('form[action="/konto/einladungen"] button').click();
  const link = await page.locator('#invite-link').inputValue();
  expect(link).toMatch(/\/einladung\/[\w-]+$/);

  const guest = await browser.newContext({ baseURL: new URL(link).origin });
  const invited = await guest.newPage();
  const cdp = await guest.newCDPSession(invited);
  await cdp.send('WebAuthn.enable');
  await cdp.send('WebAuthn.addVirtualAuthenticator', {
    options: {
      protocol: 'ctap2', transport: 'internal', hasResidentKey: true,
      hasUserVerification: true, isUserVerified: true, automaticPresenceSimulation: true,
    },
  });

  await invited.goto(link);
  await expectNoHorizontalScroll(invited);
  await invited.locator('#account-name').fill(`E2E ${Date.now()}`);
  await invited.locator('form[data-passkey="create"] button[type=submit]').click();
  await expect(invited).toHaveURL(/willkommen=1/);

  await invited.goto('/profile#zugang');
  await invited.locator('form[action="/konto/abmelden"] button').click();
  await expect(invited).toHaveURL(/\/anmelden\?abgemeldet=1/);

  await invited.locator('form[data-passkey="get"] button[type=submit]').click();
  await expect(invited).toHaveURL(/\/$/);

  // The link works once.
  await invited.goto(link);
  await expect(invited.locator('form[data-passkey="create"]')).toHaveCount(0);
  await guest.close();
});
