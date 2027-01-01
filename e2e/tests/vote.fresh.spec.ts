import { test, expect, expectNoHorizontalScroll, afterPost, removeMeal } from './fixtures';
import { ownPerson } from './diary-person';

// Vote on tonight's dish (docs/features/dish-vote.md). Fresh household (*.fresh.spec.ts): a second
// person makes "Today for" a party of two, and the vote writes tonight's dinner into the plan,
// which the shared demo household's specs must not see. Without accounts this device may pick
// for both people ("Wer wählt?"). The test takes the dinner and the person away again.

async function clearTonight(page: import('@playwright/test').Page, post: (url: string, fields: Record<string, string>) => Promise<unknown>) {
  await page.goto('/week');
  // Only tonight's dinner: other fresh specs plan other meals of today at the same time.
  const dinner = page.locator('.plan-day--today .plan-meal', { has: page.locator('.plan-meal__slot', { hasText: 'Abendessen' }) });
  for (const id of await dinner.locator('form[action="/week/remove"] input[name="id"]').evaluateAll(els => els.map(e => (e as HTMLInputElement).value))) {
    await post('/week/remove', { id });
  }
}

// Other fresh specs plan this recipe for today's breakfast or lunch while these tests run:
// never vote for it, or the day would hold it twice.
const busy = '/recipe/yellow-kartoffelstock';
async function pickable(ballot: import('@playwright/test').Locator) {
  const rows = ballot.locator('.vote__row').filter({ hasNot: ballot.page().locator(`a[href="${busy}"]`) });
  return (await rows.locator('.row__title').allTextContents()).map(t => t.trim());
}

// Tonight's dinner in the "Today" card (other fresh specs may add a breakfast or lunch to it):
// a row, or the photo on top when the dish has one (docs/features/redesign.md).
const dinnerIn = (card: import('@playwright/test').Locator, title: string) =>
  card.locator('.today-card__meal:visible, .today-hero', { has: card.page().locator('.plan-meal__title, .today-hero__title', { hasText: title }) });

test('Vote: both people pick, the last pick decides and plans the dish', async ({ page, context, baseURL }) => {
  const { personId, post } = await ownPerson(page, 'Wahl Test');
  // The party is named by id, not "alle": other fresh specs add and delete people of their
  // own while this one runs, and "alle" would count them as voters too.
  const firstHref = await page.locator('.diary__people a').filter({ hasNotText: 'Wahl Test' }).first().getAttribute('href') ?? '';
  const firstId = new URL(firstHref, 'http://x').searchParams.get('person')!;
  await context.addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${firstId},${personId}`), url: baseURL! }]);
  try {
    await clearTonight(page, post);
    await page.goto('/');
    const card = page.getByTestId('today-card');
    await expect(card.getByText('Heute Abend ist noch nichts geplant.')).toBeVisible();
    await afterPost(page, () => card.getByRole('button', { name: 'Gemeinsam wählen' }).click());

    // The ballot: three candidates, picks hidden, this device chooses for both.
    const ballot = page.getByTestId('vote-ballot');
    await expect(ballot.locator('.vote__row')).toHaveCount(3);
    await expect(ballot.getByRole('group', { name: 'Wer wählt?' }).getByRole('link')).toHaveCount(2);
    await expect(ballot.getByRole('status')).toHaveText('Noch hat niemand gewählt.');
    await expect(ballot.getByRole('button', { name: 'Jetzt entscheiden' })).toHaveCount(0);
    await expectNoHorizontalScroll(page);

    const [first] = await pickable(ballot);
    await afterPost(page, () => ballot.getByRole('button', { name: `Wählen: ${first}` }).click());
    await expect(ballot.getByRole('status')).toContainText('Gewählt');
    await expect(ballot.getByRole('status')).toContainText('Noch offen');
    // The next person who has not voted yet is chosen on its own.
    await expect(ballot.getByRole('link', { name: 'Wahl Test' })).toHaveAttribute('aria-current', 'true');
    await expect(ballot.getByRole('button', { name: 'Jetzt entscheiden' })).toBeVisible();

    // Switching back to the person who picked never shows what they picked (docs/features/dish-vote.md, decision 4).
    const firstVoter = ballot.getByRole('group', { name: 'Wer wählt?' }).getByRole('link').filter({ hasNotText: 'Wahl Test' });
    await firstVoter.click();
    await expect(firstVoter).toHaveAttribute('aria-current', 'true');
    await expect(ballot.getByTestId('vote-voted')).toBeVisible();
    await expect(ballot.locator('.vote__pick')).toHaveCount(3);
    for (const pick of await ballot.locator('.vote__pick').all()) {
      await expect(pick).toHaveText('Wählen');
      await expect(pick).not.toHaveAttribute('aria-pressed', /.*/);
    }
    await ballot.getByRole('group', { name: 'Wer wählt?' }).getByRole('link', { name: 'Wahl Test' }).click();
    await expect(ballot.getByTestId('vote-voted')).toHaveCount(0);

    // The second pick ends the vote: the dish is tonight's dinner, the result says who picked what.
    await afterPost(page, () => ballot.getByRole('button', { name: `Wählen: ${first}` }).click());
    await expect(page.getByTestId('vote-ballot')).toHaveCount(0);
    await expect(dinnerIn(card, first)).toBeVisible();
    const result = page.getByTestId('vote-result');
    await expect(result.locator('summary')).toHaveText('Gewählt mit 2 von 2 Stimmen, steht im Wochenplan.');
    await result.locator('summary').click();
    await expect(result.locator('.vote__row', { hasText: first })).toContainText('Wahl Test');
    await expectNoHorizontalScroll(page);

    // "Jetzt entscheiden" after one pick: dinner taken off the plan, a new vote, one pick, decide.
    await clearTonight(page, post);
    await page.goto('/');
    await afterPost(page, () => card.getByRole('button', { name: 'Gemeinsam wählen' }).click());
    const second = (await pickable(ballot))[1];
    await afterPost(page, () => ballot.getByRole('button', { name: `Wählen: ${second}` }).click());
    await afterPost(page, () => ballot.getByRole('button', { name: 'Jetzt entscheiden' }).click());
    await expect(dinnerIn(card, second)).toBeVisible();
    await expect(page.getByTestId('vote-result').locator('summary')).toHaveText('Gewählt mit 1 von 1 Stimmen, steht im Wochenplan.');
  } finally {
    await clearTonight(page, post);
    await post('/profile/delete', { id: personId });
    await context.clearCookies({ name: 'dao-fuer' });
  }
});

// Guests vote too (docs/features/dish-vote.md decision 8): a guest answers tonight's invitation, then
// picks on their own invitation page; the household's devices never pick for them. In this
// file because both tests vote on tonight's dinner of the same household: tests of one file
// run one after the other, separate files would race.
test('Vote: a guest of tonight picks on the invitation page and sits at the winning dish', async ({ page, context, baseURL, browser }, info) => {
  const { personId, post } = await ownPerson(page, 'Gastwahl Test');
  const firstHref = await page.locator('.diary__people a').filter({ hasNotText: 'Gastwahl Test' }).first().getAttribute('href') ?? '';
  const firstId = new URL(firstHref, 'http://x').searchParams.get('person')!;
  await context.addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${firstId},${personId}`), url: baseURL! }]);
  const guestContext = await browser.newContext({ ...info.project.use, locale: 'de-CH' });
  const guest = await guestContext.newPage();
  try {
    await clearTonight(page, post);

    // Tonight's invitation link, answered by Lena.
    const today = page.locator('.plan-day--today');
    await today.locator(':is(.plan-day__plus, .plan-day__dinner)').click();
    await today.getByRole('button', { name: 'Gäste einladen' }).click();
    const sheet = page.locator('.sheet:visible', { has: page.getByRole('button', { name: 'Link erstellen' }) });
    await sheet.getByText('Abendessen').click();
    await sheet.getByRole('button', { name: 'Link erstellen' }).click();
    const link = await page.locator('[data-testid=guest-link]').inputValue();
    await guest.goto(link);
    await guest.getByLabel('Dein Name').fill('Lena');
    await guest.locator('label[for="guest-consent"]').click();
    await guest.getByRole('button', { name: 'Senden' }).click();
    await expect(guest.locator('h1')).toHaveText('Danke, Lena!');
    await expect(guest.getByTestId('guest-vote')).toHaveCount(0); // no vote yet

    // The household starts the vote; Lena is at the table but not a chip on this device.
    await page.goto('/');
    const card = page.getByTestId('today-card');
    await afterPost(page, () => card.getByRole('button', { name: 'Gemeinsam wählen' }).click());
    const ballot = page.getByTestId('vote-ballot');
    await expect(ballot.getByRole('group', { name: 'Wer wählt?' }).getByRole('link')).toHaveCount(2);
    await expect(ballot.getByRole('group', { name: 'Wer wählt?' }).getByRole('link', { name: 'Lena' })).toHaveCount(0);
    await expect(ballot.locator('.vote__lead').first()).toContainText('Lena');

    // Lena picks on her own page: titles only, no recipe links, her own traffic light.
    await guest.reload();
    const guestBallot = guest.getByTestId('guest-vote');
    await expect(guestBallot.getByRole('heading', { name: 'Was gibt es heute Abend?' })).toBeVisible();
    await expect(guestBallot.locator('a')).toHaveCount(0);
    await expect(guestBallot.getByRole('status')).toHaveText('0 von 3 haben gewählt.');
    const [pick] = await pickable(ballot);
    await afterPost(guest, () => guestBallot.getByRole('button', { name: `Wählen: ${pick}` }).click());
    await expect(guestBallot.getByTestId('guest-vote-voted')).toBeVisible();
    await expect(guestBallot.getByRole('status')).toHaveText('1 von 3 haben gewählt.');
    await expectNoHorizontalScroll(guest);

    // The household sees Lena's ballot, decides, and Lena sits at tonight's dish.
    await page.reload();
    await expect(ballot.getByRole('status')).toContainText(/Gewählt\s*Lena/);
    await afterPost(page, () => ballot.getByRole('button', { name: 'Jetzt entscheiden' }).click());
    await expect(dinnerIn(card, pick)).toContainText('Lena');
    await expect(page.getByTestId('vote-result').locator('summary')).toHaveText('Gewählt mit 1 von 1 Stimmen, steht im Wochenplan.');

    await guest.reload();
    await expect(guest.getByTestId('guest-vote-result')).toHaveText(new RegExp(`Entschieden: Es gibt ${pick.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}\\.`));
  } finally {
    await guestContext.close();
    await clearTonight(page, post);
    await page.goto('/week');
    const end = page.locator('.plan-day--today').getByRole('button', { name: 'Link beenden' });
    if (await end.count()) {
      await afterPost(page, () => end.click());
    }
    await post('/profile/delete', { id: personId });
    await context.clearCookies({ name: 'dao-fuer' });
  }
});

// Swap and share (docs/features/dish-vote.md, decisions 3 and 7): "Tauschen" on a candidate starts a
// pick mode, the recipe page offers "Zur Wahl", and the swap clears that candidate's picks.
test('Vote: swap a candidate through the pick mode and share the link', async ({ page, context, baseURL }) => {
  const { personId, post } = await ownPerson(page, 'Tausch Test');
  const firstHref = await page.locator('.diary__people a').filter({ hasNotText: 'Tausch Test' }).first().getAttribute('href') ?? '';
  const firstId = new URL(firstHref, 'http://x').searchParams.get('person')!;
  await context.addCookies([{ name: 'dao-fuer', value: encodeURIComponent(`${firstId},${personId}`), url: baseURL! }]);
  try {
    await clearTonight(page, post);
    await page.goto('/');
    const card = page.getByTestId('today-card');
    await afterPost(page, () => card.getByRole('button', { name: 'Gemeinsam wählen' }).click());
    const ballot = page.getByTestId('vote-ballot');

    // The link to pass on: the start page's address, shared or copied.
    await expect(page.getByTestId('vote-share').locator('input')).toHaveValue(/^https?:\/\/[^/]+\/$/);
    await expect(page.getByTestId('vote-share').getByRole('button', { name: /Link (teilen|kopieren)/ }).first()).toBeVisible();

    // One person picks the candidate that is swapped next.
    const [old] = await pickable(ballot);
    await afterPost(page, () => ballot.getByRole('button', { name: `Wählen: ${old}` }).click());
    await expect(ballot.getByRole('status')).toContainText('Gewählt');
    const candidates = await ballot.locator('.vote__recipe').evaluateAll(els => els.map(e => e.getAttribute('href')));

    await ballot.getByRole('link', { name: `„${old}“ tauschen` }).click();
    await expect(page.getByText(`Wähle ein Gericht für die Wahl statt „${old}“.`)).toBeVisible();

    // A candidate's own page says it is already up; another suitable dish can go up for the vote.
    await page.goto(candidates[1]!);
    await expect(page.getByTestId('vote-swap')).toContainText('Dieses Gericht steht schon zur Wahl.');
    await page.goto('/recipes');
    const hrefs = await page.locator('.recipe-list a[href^="/recipe/"], main a[href^="/recipe/"]').evaluateAll(els => [...new Set(els.map(e => e.getAttribute('href')))]);
    let swapped = '';
    for (const href of hrefs.filter(h => h && !candidates.includes(h) && h !== busy).slice(0, 12)) {
      await page.goto(href!);
      const up = page.getByTestId('vote-swap').getByRole('button', { name: 'Zur Wahl' });
      if (await up.count()) {
        swapped = (await page.locator('h1').first().textContent())?.trim() ?? '';
        await afterPost(page, () => up.click());
        break;
      }
    }
    expect(swapped).not.toBe('');

    // Back on the list: the new dish replaces the old one, its pick is gone, the pick mode ended.
    await expect(ballot.locator('.vote__row')).toHaveCount(3);
    await expect(ballot.locator('.row__title', { hasText: swapped }).first()).toBeVisible();
    await expect(ballot.locator('.vote__recipe .row__title').filter({ hasText: new RegExp(`^${old.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}$`) })).toHaveCount(0);
    await expect(ballot.getByRole('status')).toHaveText('Noch hat niemand gewählt.');
    await expect(page.getByText('Wähle ein Gericht für die Wahl statt')).toHaveCount(0);
    await expectNoHorizontalScroll(page);
  } finally {
    await clearTonight(page, post);
    await post('/profile/delete', { id: personId });
    await context.clearCookies({ name: 'dao-fuer' });
    await context.clearCookies({ name: 'dao-wahl-tausch' });
  }
});

// "Gekocht" on the Today card (feature map, diary row): one tap logs today's dish in the diary of
// its party; the row then says "Im Tagebuch". In this file because it plans tonight's dinner, which
// clearTonight above takes away. "Today for" is the built-in person alone: other fresh specs add
// people of their own while this one runs, and a dish planned for everyone would wait for their
// diary entries too and keep "Gekocht".
test('Today card: "Gekocht" logs today\'s dish in the diary', async ({ page, context, baseURL }) => {
  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);

  // Every motion of a logged state and every roll of the meal count.
  await page.addInitScript(() => {
    const w = window as unknown as { moved: string[] };
    w.moved = [];
    document.addEventListener('animationstart', e => {
      const el = e.target as Element;
      if (el.closest('.today-card__logged') || e.animationName === 'count-in') w.moved.push(e.animationName);
    });
  });
  const moved = () => page.evaluate(() => (window as unknown as { moved: string[] }).moved);
  const twoFrames = () => page.evaluate(() => new Promise<void>(done => requestAnimationFrame(() => requestAnimationFrame(() => done()))));

  const gratin = '/recipe/yellow-kartoffelgratin';
  const lunch = '/recipe/green-haehnchen-reis';
  let today = '';
  const plan = async (recipe: string, meal: string) => {
    await page.goto(recipe);
    await page.locator('.section-dock [data-tour="plan"]').click();
    const day = page.locator('form[action="/week/plan"] select[name=day]');
    today = (await day.locator('option').first().getAttribute('value'))!;
    await day.selectOption(today);
    await page.locator('form[action="/week/plan"] select[name=meal]').selectOption(meal);
    await afterPost(page, () => page.locator('form[action="/week/plan"] button[type=submit]').click());
  };
  await plan(lunch, 'Lunch');
  await plan(gratin, 'Dinner');
  await page.goto(gratin);
  const title = (await page.locator('h1').first().innerText()).trim();

  await page.goto('/');
  const rowOf = (recipe: string) => page.getByTestId('today-card').locator('.today-card__lead, .today-card__row', { has: page.locator(`a[href="${recipe}"]`) });
  const row = rowOf(gratin);
  const cooked = row.getByTestId('today-cooked');
  await expect(cooked).toHaveText('Gekocht');
  await expectNoHorizontalScroll(page);

  await afterPost(page, () => cooked.click());
  await expect(row.getByTestId('today-logged')).toHaveText('Im Tagebuch');
  await expect(row.getByTestId('today-cooked')).toHaveCount(0);
  await expect.poll(moved).toContain('check-draw');
  await expect(page.locator('[data-just-logged]')).toHaveCount(0);
  // The dish stays reachable: its row, or the photo on top when it has one (docs/features/redesign.md).
  await expect(page.getByTestId('today-card').locator(`a[href="${gratin}"]:visible`).first()).toBeVisible();
  await expectNoHorizontalScroll(page);

  // A page that opens with the dish logged stands still.
  await page.goto('/');
  await expect(row.getByTestId('today-logged')).toBeVisible();
  await twoFrames();
  expect(await moved()).toEqual([]);

  // The next dish draws its own mark, and the meals in the diary row roll on.
  await afterPost(page, () => rowOf(lunch).getByTestId('today-cooked').click());
  await expect(rowOf(lunch).getByTestId('today-logged')).toBeVisible();
  await expect.poll(async () => [...new Set(await moved())].sort()).toEqual(['check-draw', 'count-in']);
  await expect(page.locator('[data-just-logged]')).toHaveCount(0);

  await row.getByTestId('today-logged').click();
  await expect(page.locator('.diary-item__title', { hasText: title }).first()).toBeVisible();

  // Tidy up: remove both dishes again (the diary entries stay, like meals a person logged).
  await page.goto(`/week?from=${today}`);
  for (const recipe of [gratin, lunch]) {
    const meal = page
      .locator('.plan-day', { has: page.locator(`a[href*="day=${today}"]`) })
      .locator('.plan-meal', { has: page.locator(`a[href="${recipe}"]`) });
    await afterPost(page, () => removeMeal(meal));
    await expect(meal).toHaveCount(0);
  }
});

test('Today card: with reduced motion the logged state fades in', async ({ page, context, baseURL }) => {
  await context.addCookies([{ name: 'dao-fuer', value: 'standard', url: baseURL! }]);
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.goto('/');
  // The mark is set by hand: which motion it gets is the question here, not the tap.
  const names = await page.evaluate(() => {
    document.body.insertAdjacentHTML('beforeend', '<a class="today-card__logged" data-just-logged><svg class="icon"></svg></a>');
    return getComputedStyle(document.querySelector('[data-just-logged] .icon')!).animationName;
  });
  expect(names).toBe('instant-fade');
});

test('Help explains how choosing together works', async ({ page }) => {
  await page.goto('/help');
  await page.locator('#fragen > .fold > .fold__summary').click();
  await expect(page.getByText('Wie funktioniert „Gemeinsam wählen“?')).toBeVisible();
});
