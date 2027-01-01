import { test, expect, afterPost, expectClosesSmoothly, savePerson, openExtra } from './fixtures';
import { expectAccessibleInBothSchemes } from './axe';
import type { Page } from '@playwright/test';
import { rm, writeFile } from 'node:fs/promises';
import { join } from 'node:path';

// Signing out sends Clear-Site-Data, which removes the service worker mid-request; a favicon
// it was still fetching then fails with net::ERR_FAILED in the console. Passkeys need no worker.
test.use({ serviceWorkers: 'block' });

// Accounts with passkeys (ADR 0015), driven by Chromium's virtual authenticator.
// The E2E server runs without a site password, so the first account can be set up
// directly. Accounts live in one file per server run: only the phone project runs this.

async function virtualAuthenticator(page: Page) {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send('WebAuthn.enable');
  const { authenticatorId } = await cdp.send('WebAuthn.addVirtualAuthenticator', {
    options: { protocol: 'ctap2', transport: 'internal', hasResidentKey: true, hasUserVerification: true, isUserVerified: true },
  });
  return { cdp, authenticatorId };
}

// The daily reminder (ADR 0049) for the signed-in person. Headless Chromium has no push service,
// so the browser's subscription is played by a stand-in kept in localStorage (it survives reloads);
// everything after it, the form posts and the stored state, is the real app.
async function remindersOnThisDevice(page: Page) {
  await page.addInitScript(() => {
    const key = 'BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4';
    const sub = {
      endpoint: 'https://web.push.apple.com/e2e-device',
      toJSON: () => ({ endpoint: sub.endpoint, keys: { p256dh: key, auth: 'BTBZMqHH6r4Tts7J_aSIgg' } }),
      unsubscribe: async () => { localStorage.removeItem('e2e-push'); return true; },
    };
    const pushManager = {
      getSubscription: async () => (localStorage.getItem('e2e-push') ? sub : null),
      subscribe: async () => { localStorage.setItem('e2e-push', '1'); return sub; },
    };
    const reg = { pushManager };
    Object.defineProperty(window, 'PushManager', { value: function PushManager() {}, configurable: true });
    Object.defineProperty(navigator, 'serviceWorker', {
      value: { getRegistration: async () => reg, register: async () => reg, ready: Promise.resolve(reg), addEventListener() {}, controller: null },
      configurable: true,
    });
    Object.defineProperty(Notification, 'permission', { get: () => 'granted', configurable: true });
    Notification.requestPermission = async () => 'granted';
  });

  await page.goto('/profile');
  const row = page.getByTestId('reminders-row');
  await expect(row).toContainText('Aus');
  await row.click();
  await expect(page).toHaveURL(/\/profile\/reminders$/);
  const on = page.getByTestId('reminders-on');
  await expect(on).not.toBeChecked();
  await expect(page.getByText('Um wie viel Uhr?')).toBeHidden();

  // On: the hour and the kinds appear, and the device is remembered.
  const saved = page.waitForResponse(r => r.url().endsWith('/reminders') && r.request().method() === 'POST');
  await page.locator('label[for="reminders-on"]').click();
  expect((await saved).status()).toBe(200);
  await expect(page.getByText('Um wie viel Uhr?')).toBeVisible();
  const hour = page.waitForResponse(r => r.url().endsWith('/reminders') && r.request().method() === 'POST');
  await page.locator('.reminders__hour label', { hasText: '20' }).click();
  expect((await hour).status()).toBe(200);
  const kind = page.waitForResponse(r => r.url().endsWith('/reminders') && r.request().method() === 'POST');
  await page.locator('label[for="reminders-Thaw"]').click();
  expect((await kind).status()).toBe(200);
  await page.reload();
  await expect(on).toBeChecked();
  await expect(page.locator('.reminders__hour input[value="20"]')).toBeChecked();
  await expect(page.locator('#reminders-Thaw')).not.toBeChecked();
  await expect(page.locator('#reminders-Fresh')).toBeChecked();
  await page.goto('/profile');
  await expect(row).toContainText('20 Uhr');

  // Export slips are offered once the household has had one (here a redeemed one, which shows nowhere else).
  const slips = join(process.env.E2E_DATA!, 'export-slips.json');
  const at = new Date().toISOString();
  await writeFile(slips, JSON.stringify([{
    id: 'e2e-slip', marketId: 'node/1', market: 'Testladen Konstanz', country: 'DE', day: at.slice(0, 10), amount: 80, earns: true, stampedAt: at, redeemedAt: at,
  }]));
  // Removed also when a step fails, so that the specs after this one start without it.
  try {
    await row.click();
    const take = page.locator('#reminders-TakeAlong');
    await expect(take).not.toBeChecked();
    const added = page.waitForResponse(r => r.url().endsWith('/reminders') && r.request().method() === 'POST');
    await page.locator('label[for="reminders-TakeAlong"]').click();
    expect((await added).status()).toBe(200);
    await page.reload();
    await expect(take).toBeChecked();
    await page.goto('/profile');
    await expect(row).toContainText('Ausfuhrscheine');
  } finally {
    await rm(slips);
  }

  // Off again: the server forgets the device.
  await row.click();
  const off = page.waitForResponse(r => r.url().endsWith('/reminders') && r.request().method() === 'POST');
  await page.locator('label[for="reminders-on"]').click();
  expect((await off).status()).toBe(200);
  await page.goto('/profile');
  await expect(row).toContainText('Aus');
}

// Somebody else is signed in on the other device: beside moving the cooking there, the card offers cooking
// together, with the cook at the stove (docs/features/cooking-on-another-device.md).
async function joinTheCook(cook: Page, other: Page) {
  const recipe = 'yellow-kartoffelstock';
  const join = other.locator(`[data-cook-offer="${recipe}"] a`);
  await cook.goto(`/recipe/${recipe}/cook`);
  // The start page offers what was cooked last; specs beside this one cook as well.
  await expect(async () => {
    const at = await cook.evaluate(() => (window as any).daoCook.current() as number);
    const told = cook.waitForResponse(r => new URL(r.url()).pathname === '/cook-now' && r.request().method() === 'POST');
    await cook.locator('.cook-step.is-current').getByRole('link', { name: at > 0 ? 'Zurück' : 'Weiter' }).click();
    await told;
    await other.goto('/');
    await expect(join).toBeVisible({ timeout: 1000 });
  }).toPass();
  await expect(join).toHaveAccessibleName('Zu zweit kochen');
  await join.click();
  await expect(other).toHaveURL(new RegExp(`/recipe/${recipe}/cook`));
  await other.locator('[popovertarget="cook-pair-sheet"]').first().click();
  await expect(other.locator('#cook-pair-sheet input[name="stove"][value="standard"]')).toBeChecked();
  await expect(other.locator('#cook-pair-sheet input[name="beside"]:checked')).not.toHaveValue('standard');
  await cook.locator('.cook__bar [data-swipe-close]').click();
  await expect(cook).toHaveURL(new RegExp(`/recipe/${recipe}$`));
  await other.goto('/profile');
  await other.locator('#leute a.row', { hasText: 'Robin' }).click();
}

test('Set up, invite, sign out and sign in again with passkeys', async ({ page, browser }, testInfo) => {
  test.slow(); // three people on three devices, and the reminders of one of them: over the usual limit on a slow runner
  test.skip(testInfo.project.name !== 'handy', 'one account file per server run');
  const first = await virtualAuthenticator(page);

  // Access lives with each person; the overview only offers setting up the first account.
  await page.goto('/profile');
  await page.locator('#setup-name').fill('Alex');
  await page.locator('#zugang form[data-passkey="create"] button[type="submit"]').click();
  // A new account picks who it is, then lands on that person's settings.
  await expect(page).toHaveURL(/\/profile\?welcome=1/);
  await expect(page.locator('#access-person')).toBeInViewport();
  // First a new person of your own, which then gets deleted: your access must stay in reach.
  await page.locator('#access-person').selectOption('neu');
  await page.locator('form[action="/account/person"] button[type="submit"]').click();
  await expect(page).toHaveURL(/\/profile\/person\/[^/?]+\?welcome=1/);
  // Nothing is preset for them: the welcome asks what they avoid.
  await expect(page.locator('.notice--info')).toContainText('Willkommen');
  await expect(page.getByTestId('person-row-intolerances')).toContainText('Keine');
  // Saved with nothing chosen it asks, like "Person hinzufügen".
  await page.locator('.person-form__footer button').click();
  await expect(page.locator('[data-no-restrictions]')).toBeInViewport();
  await expect(page).toHaveURL(/\?welcome=1/);
  await expect(page.locator('#zugang form[action="/account/sign-out"]')).toBeVisible();
  await page.locator('form[action="/profile/delete"] button').click();
  await expect(page).toHaveURL(/\/profile\?deleted=1/);
  await expect(page.locator('#zugang form[action="/account/sign-out"]')).toBeVisible();
  await expect(page.locator('#zugang form[action="/account/token"]')).toBeVisible();
  await expect(page.locator('#zugang form[data-passkey="create"]')).toBeVisible(); // add a passkey
  await page.goto('/profile/access'); // the old address no longer leads to the deleted person
  await expect(page).toHaveURL(/\/profile$/);
  await page.locator('#access-person').selectOption('standard');
  await page.locator('form[action="/account/person"] button[type="submit"]').click();
  await expect(page).toHaveURL(/\/profile\/person\/standard\?person=1/);
  await expect(page.locator('.person-head__avatar--me')).toBeVisible(); // your own person

  await remindersOnThisDevice(page);
  await page.goto('/profile/person/standard');
  await expect(page.locator('#zugang form[action="/account/sign-out"]')).toBeVisible();

  // The agent key for cloud checks (ADR 0038): shown once, then only "active since", deletable.
  await page.locator('#zugang form[action="/account/agent"] button').click();
  await expect(page.locator('#agent-key')).toHaveValue(/^daoagent_/);
  await page.reload();
  await expect(page.locator('#agent-key')).toHaveCount(0);
  await expect(page.locator('#zugang form[action="/account/remove-agent"]')).toBeVisible();
  // The extension token uses the same one-time field.
  await page.locator('#zugang form[action="/account/token"] button').click();
  await expect(page.locator('#extension-token')).toHaveValue(/^dao_/);
  await page.locator('#zugang form[action="/account/remove-agent"] button').click();
  await expect(page.locator('#zugang form[action="/account/remove-agent"]')).toHaveCount(0);
  await expect(page.locator('#zugang form[action="/account/agent"]')).toBeVisible();

  // The share key for the iPhone image Shortcut (ADR 0081): created on the person page, shown
  // once, deletable; created again in the Shortcut guide, it shows there with the guide open.
  await page.locator('#zugang form[action="/account/share-key"] button').click();
  await expect(page.locator('#share-key')).toHaveValue(/^daoshare_/);
  await page.locator('#zugang form[action="/account/remove-share-key"] button').click();
  await expect(page.locator('#zugang form[action="/account/remove-share-key"]')).toHaveCount(0);
  await page.goto('/guide/share?device=iphone');
  const images = page.getByTestId('image-shortcut');
  await images.locator('summary').click();
  await expect(images.locator('#image-header')).toHaveValue('X-DAO-Share');
  await images.locator('form[action="/account/share-key"] button').click();
  await expect(page).toHaveURL(/\/guide\/share\?device=iphone/);
  await expect(images).toHaveAttribute('open', '');
  const shareKey = await images.locator('#share-key').inputValue();
  expect(shareKey).toMatch(/^daoshare_/);
  // The Shortcut's request: the key in the header, the image in the form field "image". This
  // server has no Claude key, so the key is accepted and the answer says reading is off (no 401).
  const shared = await page.request.post('/share/image', {
    headers: { 'X-DAO-Share': shareKey, 'Accept-Language': 'de' },
    multipart: { image: { name: 'screenshot.png', mimeType: 'image/png', buffer: Buffer.from([137, 80, 78, 71]) } },
  });
  expect(shared.status()).toBe(503);
  expect(await shared.text()).toContain('ausgeschaltet');
  await page.goto('/profile/person/standard');
  await page.locator('#zugang form[action="/account/remove-share-key"] button').click();
  await expect(page.locator('#zugang form[action="/account/share-key"]')).toBeVisible();

  // Invite someone from their own page: add the person, open them, one-time link.
  await page.goto('/profile/person/new');
  await page.locator('#name').fill('Robin');
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?saved=1/);
  await page.locator('#leute a.row', { hasText: 'Robin' }).click();
  await page.locator('#zugang form[action="/account/invite"] button').click();
  // Ended right away: the code closes before the page without it arrives; then a new one.
  const endInvite = page.locator('#zugang form[action="/account/end-invite"] button');
  await expectClosesSmoothly(page, ['.invite-code', '#zugang .row:has(form[data-ends-link])'], () => endInvite.click());
  // The same without motion: the link really stops working, not only its row on the screen.
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.locator('#zugang form[action="/account/invite"] button').click();
  const ended = await page.locator('#access-link').inputValue();
  const invites = async () => (await (await page.request.get(ended)).text()).includes('data-passkey="create"');
  expect(await invites()).toBe(true);
  await endInvite.click();
  await expect(endInvite).toHaveCount(0);
  await expect.poll(invites).toBe(false);
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  await page.locator('#zugang form[action="/account/invite"] button').click();
  const link = await page.locator('#access-link').inputValue();
  expect(link).toContain('/invite/');
  // One open invitation is enough: the button gives way to the invitation with "Beenden".
  await expect(page.locator('#zugang form[action="/account/invite"]')).toHaveCount(0);
  await expect(page.locator('#zugang form[action="/account/end-invite"]')).toBeVisible();
  await expect(page.locator('.invite-code__qr')).toBeInViewport({ ratio: 1 }); // nothing to scroll before somebody can scan it
  await expect(page.getByRole('img', { name: 'QR-Code: Einladung für Robin' })).toBeVisible(); // named for a screen reader
  // What the app's scan button does with a code: only our own invitations open.
  expect(await page.evaluate(() => ['https://example.org/invite/abc', `${location.origin}/shopping`, 'no link']
    .map(text => (window as unknown as { dao: { openInvitation(t: string): boolean } }).dao.openInvitation(text)))).toEqual([false, false, false]);
  const scanning = await page.context().newPage();
  await scanning.goto('/profile');
  await scanning.evaluate(text => (window as unknown as { dao: { openInvitation(t: string): boolean } }).dao.openInvitation(text), link);
  await expect(scanning).toHaveURL(link);
  await scanning.close();

  const guestContext = await browser.newContext();
  // The guest plays an older browser without the WebAuthn JSON helpers (manual path in passkey.js).
  await guestContext.addInitScript(() => {
    const pkc = window.PublicKeyCredential as unknown as Record<string, unknown> & { prototype: Record<string, unknown> };
    delete pkc.prototype.toJSON;
    delete pkc.parseCreationOptionsFromJSON;
    delete pkc.parseRequestOptionsFromJSON;
  });
  const guest = await guestContext.newPage();
  await virtualAuthenticator(guest);
  await guest.goto(link);
  expect(await guest.evaluate(() => typeof PublicKeyCredential.prototype.toJSON)).toBe('undefined');
  await expect(guest.locator('#invite-name')).toHaveValue('Robin');
  // The invitation form only a valid link opens: the accessibility gate checks it here (a11y.spec.ts).
  await expectAccessibleInBothSchemes(guest);
  await guest.locator('form[data-passkey="create"] button[type="submit"]').click();
  // Invited from Robin's page, the new account is Robin and lands on Robin's settings.
  await expect(guest).toHaveURL(/\/profile\/person\/[^/?]+\?welcome=1/);
  await expect(guest.locator('input[name="name"]')).toHaveValue('Robin');
  // The inviting phone sees it without a tap: the code gives way to who came in, then to the new state.
  const code = page.getByTestId('invite-code');
  await expectClosesSmoothly(page, ['.invite-code'], async () => {
    await expect(code).toContainText('Robin ist dabei');
    await expect(code.getByRole('img')).toHaveCount(0);
    await expect(page.locator('#access-link')).toHaveValue('');
  });
  await expect(page.locator('#zugang')).toContainText('Robin meldet sich selbst an');
  await joinTheCook(page, guest);
  await guest.locator('form[action="/profile/delete"] button').click(); // keep the shared demo data as it was
  // Robin deletes their own account (two accounts, so it is allowed) after a confirm step.
  await guest.goto('/profile');
  const remove = guest.locator('#zugang .delete-account');
  await expect(remove.locator('form[action="/account/delete"]')).toBeHidden();
  await remove.locator('summary').click();
  await remove.locator('form[action="/account/delete"] button').click();
  await expect(guest).toHaveURL(/\/sign-in\?deleted=1/);
  await expect(guest.locator('.notice')).toBeVisible();
  await guest.goto(link);
  await expect(guest.locator('.empty')).toBeVisible(); // used once, then invalid
  await expect(guest.locator('#invite-name')).toHaveCount(0);
  await guestContext.close();

  // Another household: a link from the overview starts a fresh, separate household.
  await page.goto('/profile/person/new');
  await page.locator('#name').fill('Mika');
  await savePerson(page);
  await expect(page).toHaveURL(/\/profile\?saved=1/);
  // Other households sit behind the last row of the household section.
  await page.getByTestId('households-row').click();
  await expect(page).toHaveURL(/\/profile\/households$/);
  await page.locator('#household-name').fill('Nachbarn');
  await page.locator('#haushalte form[action="/account/invite-household"] button').click();
  // Shown once: a live refresh must not render the page without it.
  await expect(page.locator('[data-live-hold] #household-link')).toHaveCount(1);
  const householdLink = await page.locator('#household-link').inputValue();
  expect(householdLink).toContain('/invite/');
  await expect(page.locator('#haushalte .row', { hasText: 'Nachbarn' })).toBeVisible();

  const neighbourContext = await browser.newContext();
  const neighbour = await neighbourContext.newPage();
  await virtualAuthenticator(neighbour);
  await neighbour.goto(householdLink);
  await expect(neighbour.locator('.page-subtitle')).toContainText('Nachbarn');
  await neighbour.locator('#invite-name').fill('Kim');
  await neighbour.locator('form[data-passkey="create"] button[type="submit"]').click();
  await expect(neighbour).toHaveURL(/\/profile\?welcome=1/);
  // A household of its own: none of ours (Mika, Alex), and it cannot start further households.
  await expect(neighbour.locator('main')).not.toContainText('Mika');
  await expect(neighbour.locator('main')).not.toContainText('Alex');
  await expect(neighbour.getByTestId('households-row')).toContainText('Nachbarn');
  await neighbour.goto('/profile/households');
  await expect(neighbour.locator('#haushalte form[action="/account/invite-household"]')).toHaveCount(0);
  await expect(neighbour.locator('.household-own [data-testid="household-delete"]')).toBeVisible();
  // Sending a vetted recipe: not theirs yet, then in their list with who sent it.
  const recipe = '/recipe/green-haehnchen-reis';
  await neighbour.goto(recipe);
  await expect(neighbour.locator('button[data-tour="recipe-more"]')).toHaveCount(0);
  await page.goto(recipe);
  await page.locator('button[data-tour="recipe-more"]').click();
  await page.locator('#recipe-more button[popovertarget="recipe-share"]').click();
  await expect(page.locator('#recipe-more')).toBeHidden(); // handed over, not stacked
  const send = page.locator('#recipe-share form.share-household');
  await expect(send).toBeVisible();
  await send.locator('button[type="submit"]').click();
  await expect(page.locator('#recipe-share')).toBeVisible(); // the sheet stays open with the status
  await expect(page.locator('#recipe-share .share-household__done')).toContainText('Nachbarn');
  // The "sent" state shows once: a tap in another sheet keeps the share sheet closed.
  await page.locator('#recipe-share button[popovertargetaction="hide"]').click();
  const guests = page.locator('#audience-label-guest');
  await page.locator('.portions__party').click(); // on the recipe page "Heute für" opens from the party line
  await afterPost(page, () => guests.locator('button[name="guests"][value="plus"]').click());
  await expect(guests).toBeVisible();
  await afterPost(page, () => guests.locator('button[name="guests"][value="minus"]').click());
  await expect(page.locator('#recipe-share')).toBeHidden();
  await expect(page).not.toHaveURL(/sent=/);
  await neighbour.goto(recipe);
  await openExtra(neighbour, '.recipe__categories');
  await expect(neighbour.locator('.recipe-shared-from')).toBeVisible();
  await neighbour.goto('/profile');
  // Kim is the only account of the new household, so it cannot delete itself.
  await expect(neighbour.locator('#zugang .delete-account .hint')).toBeVisible();
  // The household from the operator's side: listed with its delete step, the used link is gone.
  await page.goto('/profile');
  await expect(page.getByTestId('households-row')).toContainText('1 Haushalt');
  await page.goto('/profile/households');
  await expect(page.locator('#haushalte [data-testid="households"] .row', { hasText: 'Nachbarn' })).toBeVisible();
  await expect(page.locator('#haushalte form[action="/account/end-invite"]')).toHaveCount(0);
  // Delete the household: a wrong name deletes nothing, its name deletes it and signs out.
  await neighbour.goto('/profile/households');
  const deleteHousehold = neighbour.locator('#haushalte [data-testid="household-delete"]');
  await expect(deleteHousehold.locator('form')).toBeHidden();
  await deleteHousehold.locator('summary').click();
  await deleteHousehold.locator('input[name="name"]').fill('Andere');
  await deleteHousehold.locator('button[type="submit"]').click();
  await expect(neighbour).toHaveURL(/error=haushalt-name/);
  await expect(neighbour.locator('#haushalte .notice')).toBeInViewport();
  await deleteHousehold.locator('summary').click();
  await deleteHousehold.locator('input[name="name"]').fill(' nachbarn ');
  await deleteHousehold.locator('button[type="submit"]').click();
  await expect(neighbour).toHaveURL(/\/sign-in\?deleted=haushalt/);
  await expect(neighbour.locator('.notice')).toBeVisible();
  await neighbourContext.close();
  // Gone for the operator too; Mika goes again to keep the shared demo data as it was.
  await page.goto('/profile/households');
  await expect(page.locator('#haushalte .row', { hasText: 'Nachbarn' })).toHaveCount(0);
  await page.goto('/profile');
  await page.locator('#leute a.row', { hasText: 'Mika' }).click();
  await page.locator('form[action="/profile/delete"] button').click();
  await expect(page).toHaveURL(/\/profile\?deleted=1/);

  // Sign out and back in with the first passkey.
  await page.goto('/profile/person/standard');
  await page.locator('form[action="/account/sign-out"] button').click();
  await expect(page).toHaveURL(/\/sign-in/);
  await page.locator('form[data-passkey="get"] button[type="submit"]').click();
  await expect(page).toHaveURL(/\/$/);
  await page.goto('/profile/access'); // the old address forwards to your own person
  await expect(page).toHaveURL(/\/profile\/person\/standard$/);
  await expect(page.locator('form[action="/account/sign-out"]')).toBeVisible();
  // The last account cannot delete itself: a hint instead of the button.
  await expect(page.locator('.delete-account .hint')).toBeVisible();
  await expect(page.locator('form[action="/account/delete"]')).toHaveCount(0);
  expect((await first.cdp.send('WebAuthn.getCredentials', { authenticatorId: first.authenticatorId })).credentials).toHaveLength(1);
});
