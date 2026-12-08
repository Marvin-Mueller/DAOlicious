import { test, expect, expectNoHorizontalScroll, afterPost } from './fixtures';
import { ownPerson } from './diary-person';

// Vote on tonight's dish (wish 31b, ADR 0050). Fresh household (*.fresh.spec.ts): a second
// person makes "Today for" a party of two, and the vote writes tonight's dinner into the plan,
// which the shared demo household's specs must not see. Without accounts this device may pick
// for both people ("Wer wählt?"). The test takes the dinner and the person away again.

async function clearTonight(page: import('@playwright/test').Page, post: (url: string, fields: Record<string, string>) => Promise<unknown>) {
  await page.goto('/woche');
  for (const id of await page.locator('form[action="/woche/entfernen"] input[name="id"]').evaluateAll(els => els.map(e => (e as HTMLInputElement).value))) {
    await post('/woche/entfernen', { id });
  }
}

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

    const first = (await ballot.locator('.vote__row .row__title').first().textContent())!.trim();
    await afterPost(page, () => ballot.getByRole('button', { name: `Wählen: ${first}` }).click());
    await expect(ballot.getByRole('status')).toContainText('Gewählt:');
    await expect(ballot.getByRole('status')).toContainText('Noch offen:');
    // The next person who has not voted yet is chosen on its own.
    await expect(ballot.getByRole('link', { name: 'Wahl Test' })).toHaveAttribute('aria-current', 'true');
    await expect(ballot.getByRole('button', { name: 'Jetzt entscheiden' })).toBeVisible();

    // Switching back to the person who picked never shows what they picked (ADR 0050, decision 4).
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
    await expect(card.locator('.today-card__meal .plan-meal__title')).toHaveText(first);
    const result = page.getByTestId('vote-result');
    await expect(result.locator('summary')).toHaveText('Gewählt mit 2 von 2 Stimmen, steht im Wochenplan.');
    await result.locator('summary').click();
    await expect(result.locator('.vote__row', { hasText: first })).toContainText('Wahl Test');
    await expectNoHorizontalScroll(page);

    // "Jetzt entscheiden" after one pick: dinner taken off the plan, a new vote, one pick, decide.
    await clearTonight(page, post);
    await page.goto('/');
    await afterPost(page, () => card.getByRole('button', { name: 'Gemeinsam wählen' }).click());
    const second = (await ballot.locator('.vote__row .row__title').nth(1).textContent())!.trim();
    await afterPost(page, () => ballot.getByRole('button', { name: `Wählen: ${second}` }).click());
    await afterPost(page, () => ballot.getByRole('button', { name: 'Jetzt entscheiden' }).click());
    await expect(card.locator('.today-card__meal .plan-meal__title')).toHaveText(second);
    await expect(page.getByTestId('vote-result').locator('summary')).toHaveText('Gewählt mit 1 von 1 Stimmen, steht im Wochenplan.');
  } finally {
    await clearTonight(page, post);
    await post('/profile/loeschen', { id: personId });
    await context.clearCookies({ name: 'dao-fuer' });
  }
});

test('Help explains how choosing together works', async ({ page }) => {
  await page.goto('/hilfe');
  await expect(page.getByText('Wie funktioniert „Gemeinsam wählen“?')).toBeVisible();
});
