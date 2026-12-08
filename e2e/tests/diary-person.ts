// Shared by the diary specs.

type Page = import('@playwright/test').Page;

// A person of its own for tests that change state other tests would see; delete it in finally.
export async function ownPerson(page: Page, name: string, fields: Record<string, string> = {}) {
  const token = async () => {
    await page.goto('/tagebuch');
    return page.locator('input[name="__RequestVerificationToken"]').first().inputValue();
  };
  const post = async (url: string, fields: Record<string, string>) =>
    page.request.post(url, { form: { __RequestVerificationToken: await token(), ...fields }, maxRedirects: 0 });
  await post('/profile/speichern', { id: '', name, ...fields });
  await page.goto('/tagebuch');
  const href = await page.locator('.diary__people a', { hasText: name }).getAttribute('href') ?? '';
  const personId = new URL(href, 'http://x').searchParams.get('person')!;
  return { personId, post };
}
