import { test, expect, expectNoHorizontalScroll } from './fixtures';
import type { Page } from '@playwright/test';

// Voice in the cooking mode (docs/features/voice-in-cooking-mode.md, wish 22b). The real microphone is never used: the
// speech APIs are replaced before the page loads, the same way the passkey tests replace
// the authenticator. window.__say(text) delivers a final transcript to the running recognizer.

const recipe = '/recipe/green-haehnchen-reis';

type Fake = { state: string; voices: boolean };

async function stubSpeech(page: Page, fake: Fake) {
  await page.addInitScript(({ state, voices }) => {
    const w = window as unknown as Record<string, unknown>;
    class FakeRecognition {
      static available = async () => { w.__probes = ((w.__probes as number) ?? 0) + 1; return state; };
      static install = async () => { w.__installed = true; return true; };
      lang = '';
      continuous = false;
      interimResults = false;
      processLocally = false;
      onresult: ((e: unknown) => void) | null = null;
      onend: (() => void) | null = null;
      onerror: ((e: unknown) => void) | null = null;
      start() { w.__rec = this; w.__lang = this.lang; w.__local = this.processLocally; }
      abort() { if (w.__rec === this) w.__rec = null; }
      stop() { this.abort(); }
    }
    w.SpeechRecognition = state === 'none' ? undefined : FakeRecognition;
    w.webkitSpeechRecognition = undefined;
    w.__say = (text: string) => {
      const rec = w.__rec as FakeRecognition | null;
      const result = Object.assign([{ transcript: text }], { isFinal: true });
      rec?.onresult?.({ resultIndex: 0, results: [result] });
    };
    w.__spoken = [] as string[];
    class FakeUtterance { text: string; voice: unknown = null; lang = ''; onend: (() => void) | null = null; onerror: (() => void) | null = null; constructor(t: string) { this.text = t; } }
    w.SpeechSynthesisUtterance = FakeUtterance;
    Object.defineProperty(window, 'speechSynthesis', {
      configurable: true,
      value: {
        getVoices: () => voices ? [{ lang: 'de-CH', localService: true, name: 'Lokal' }, { lang: 'de-DE', localService: false, name: 'Cloud' }] : [],
        speak: (u: FakeUtterance) => { (w.__spoken as string[]).push(u.text); setTimeout(() => u.onend?.(), 0); },
        cancel: () => {},
        addEventListener: () => {},
      },
    });
  }, fake);
}

const say = (page: Page, text: string) => page.evaluate(t => (window as unknown as { __say: (s: string) => void }).__say(t), text);

test('Voice moves through the steps, starts and stops a timer, and turns off', async ({ page }) => {
  await stubSpeech(page, { state: 'available', voices: true });
  await page.goto(`${recipe}/kochen`);
  const mic = page.locator('.cook__bar [data-voice-toggle]');
  await expect(mic).toBeVisible();
  await expect(mic).toHaveAttribute('aria-pressed', 'false');

  // First switch-on: the sheet explains the commands and that nothing leaves the device.
  await mic.click();
  const intro = page.locator('#voice-intro');
  await expect(intro).toBeVisible();
  await expect(intro).toContainText('bleibt auf dem Gerät');
  await intro.locator('[data-voice-go]').click();
  await expect(intro).toBeHidden();
  await expect(mic).toHaveAttribute('aria-pressed', 'true');
  expect(await page.evaluate(() => (window as unknown as { __local: boolean }).__local)).toBe(true);
  expect(await page.evaluate(() => (window as unknown as { __lang: string }).__lang)).toBe('de-CH');

  // "okay weiter": step 1 shows and the pill says what was heard.
  await say(page, 'Okay, weiter!');
  await expect(page.locator('#schritt-1')).toHaveClass(/is-current/);
  await expect(page.locator('[data-voice-pill]')).toHaveText('Weiter');

  // A sentence with "weiter" in the middle is ignored.
  await say(page, 'weiter so und dann');
  await expect(page.locator('#schritt-1')).toHaveClass(/is-current/);

  // The first step comes in two parts; its time is in the second.
  await say(page, 'nächster Schritt');
  await expect(page.locator('#schritt-2')).toHaveClass(/is-current/);

  // "Timer starten" starts the step's timer; "Timer stoppen" ends it.
  await say(page, 'Timer starten');
  await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(1);
  await say(page, 'Timer stoppen');
  await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(0);

  // "zurück" goes back, "Stopp" turns listening off.
  await say(page, 'zurück');
  await expect(page.locator('#schritt-1')).toHaveClass(/is-current/);
  await say(page, 'Timer starten');
  await expect(page.locator('[data-voice-pill]')).toHaveText('In diesem Schritt gibt es keine Zeit.');
  await expect(page.locator('[data-cook-timers] .cook-timer')).toHaveCount(0);
  await say(page, 'Stopp');
  await expect(mic).toHaveAttribute('aria-pressed', 'false');
  await expect(mic).toHaveAttribute('aria-label', 'Sprachsteuerung einschalten');

  // The sheet shows only once per device.
  await mic.click();
  await expect(intro).toBeHidden();
  await expect(mic).toHaveAttribute('aria-pressed', 'true');
  await expectNoHorizontalScroll(page);
});

test('Read-aloud speaks the current step with a voice on the device', async ({ page }) => {
  await stubSpeech(page, { state: 'available', voices: true });
  await page.goto(`${recipe}/kochen#schritt-2`);
  const read = page.locator('#schritt-2 [data-voice-read]');
  await expect(read).toBeVisible();
  await read.click();
  const spoken = await page.evaluate(() => (window as unknown as { __spoken: string[] }).__spoken);
  expect(spoken).toHaveLength(1);
  expect(spoken[0]).toContain('Schritt 1 von 5, Teil 2 von 2.');
  expect(spoken[0]).toContain('25–30 Minuten gar ziehen lassen');
  // The amount follows "Today for", so only the name is checked.
  expect(spoken[0]).toMatch(/Dafür brauchst du: .*Hähnchenschenkel/);
});

test('Without speech on the device there is no microphone and no read-aloud', async ({ page }) => {
  await stubSpeech(page, { state: 'none', voices: false });
  await page.goto(`${recipe}/kochen#schritt-1`);
  await expect(page.locator('#schritt-1')).toHaveClass(/is-current/);
  await expect(page.locator('[data-voice-toggle]')).toBeHidden();
  await expect(page.locator('#schritt-1 [data-voice-read]')).toBeHidden();
});

test('Opening the cooking mode never asks the speech engine', async ({ page }) => {
  // Some Chromium builds without an engine crash the tab on that question, so it waits for a tap.
  await stubSpeech(page, { state: 'available', voices: true });
  await page.goto(`${recipe}/kochen`);
  await expect(page.locator('[data-voice-toggle]')).toBeVisible();
  await page.locator('#schritt-0 a.btn--primary').click();
  await expect(page.locator('#schritt-1')).toHaveClass(/is-current/);
  expect(await page.evaluate(() => (window as unknown as { __probes?: number }).__probes ?? 0)).toBe(0);
});

test('Cloud-only recognition says so on the first tap and puts the microphone away', async ({ page }) => {
  await stubSpeech(page, { state: 'unavailable', voices: true });
  await page.goto(`${recipe}/kochen`);
  await expect(page.locator('#schritt-0 [data-voice-read]')).toBeVisible();
  const mic = page.locator('[data-voice-toggle]');
  await mic.click();
  await page.locator('#voice-intro [data-voice-go]').click();
  await expect(page.locator('[data-voice-pill]')).toHaveText('Sprachsteuerung geht auf diesem Gerät nur über das Internet. Darum bleibt sie aus.');
  await expect(mic).toBeHidden();
  expect(await page.evaluate(() => (window as unknown as { __rec?: unknown }).__rec ?? null)).toBeNull();
});

test('A speech pack the browser still has to load is installed on the first switch-on', async ({ page }) => {
  await stubSpeech(page, { state: 'downloadable', voices: false });
  await page.goto(`${recipe}/kochen`);
  await page.locator('[data-voice-toggle]').click();
  await page.locator('#voice-intro [data-voice-go]').click();
  await expect(page.locator('[data-voice-toggle]')).toHaveAttribute('aria-pressed', 'true');
  expect(await page.evaluate(() => (window as unknown as { __installed?: boolean }).__installed)).toBe(true);
});

test('Commands match at the end of what was said, without accents or punctuation', async ({ page }) => {
  await page.goto(`${recipe}/kochen`);
  const result = await page.evaluate(() => {
    const { matchCommand } = (window as unknown as { daoVoice: { matchCommand: (t: string, p: Record<string, string[]>) => string | null } }).daoVoice;
    const de = { next: ['weiter', 'nächster Schritt'], back: ['zurück'], 'stop-timer': ['Timer stoppen'], off: ['Stopp'], timer: ['Timer starten'] };
    const es = { next: ['siguiente'], timer: ['iniciar temporizador'], plus: ['un minuto más'] };
    return [
      matchCommand('Weiter', de), matchCommand('okay weiter', de), matchCommand('Nächster Schritt.', de),
      matchCommand('naechster schritt', de), matchCommand('weiter so', de), matchCommand('zuruck', de),
      matchCommand('Timer stoppen', de), matchCommand('stopp', de), matchCommand('', de),
      matchCommand('por favor un minuto mas', es), matchCommand('Iniciar temporizador', es),
    ];
  });
  expect(result).toEqual(['next', 'next', 'next', null, null, 'back', 'stop-timer', 'off', null, 'plus', 'timer']);
});

const spokenTexts = (page: Page) => page.evaluate(() => (window as unknown as { __spoken: string[] }).__spoken);

test('"Read new steps aloud" reads each step moved to, without the microphone, and stays on for this device', async ({ page }) => {
  // As on an iPhone: a local voice, no recognition on the device.
  await stubSpeech(page, { state: 'none', voices: true });
  await page.goto(`${recipe}/kochen`);
  await expect(page.locator('[data-voice-toggle]')).toBeHidden();
  const auto = page.locator('.cook__bar [data-voice-auto]');
  await expect(auto).toBeVisible();
  await expect(auto).toHaveAttribute('aria-pressed', 'false');
  await expect(auto).toHaveAttribute('aria-label', 'Neue Schritte vorlesen');

  // Moving on while it is off reads nothing.
  await page.locator('#schritt-0 a.btn--primary').click();
  await expect(page.locator('#schritt-1')).toHaveClass(/is-current/);
  expect(await spokenTexts(page)).toHaveLength(0);

  // Switching it on reads the step on screen and says what it does.
  await auto.click();
  await expect(auto).toHaveAttribute('aria-pressed', 'true');
  await expect(auto).toHaveAttribute('aria-label', 'Neue Schritte nicht mehr vorlesen');
  await expect(page.locator('[data-voice-pill]')).toHaveText('Jeder neue Schritt wird vorgelesen');
  await expect.poll(() => spokenTexts(page)).toHaveLength(1);
  expect((await spokenTexts(page))[0]).toContain('Schritt 1 von 5, Teil 1 von 2.');

  // The next step is read when it opens.
  await page.locator('#schritt-1 a.btn--primary').click();
  await expect(page.locator('#schritt-2')).toHaveClass(/is-current/);
  await expect.poll(() => spokenTexts(page)).toHaveLength(2);
  expect((await spokenTexts(page))[1]).toContain('Schritt 1 von 5, Teil 2 von 2.');

  // Opening the cooking mode again keeps the choice but reads nothing by itself.
  await page.reload();
  await expect(auto).toHaveAttribute('aria-pressed', 'true');
  expect(await spokenTexts(page)).toHaveLength(0);

  // Off again: moving on stays quiet.
  await auto.click();
  await expect(auto).toHaveAttribute('aria-pressed', 'false');
  await expect(page.locator('[data-voice-pill]')).toHaveText('Vorlesen aus');
  await page.locator('#schritt-2 a.btn--primary').click();
  await expect(page.locator('#schritt-3')).toHaveClass(/is-current/);
  expect(await spokenTexts(page)).toHaveLength(0);
  await expectNoHorizontalScroll(page);
});

test('Without a voice on the device there is no "Read new steps aloud" switch', async ({ page }) => {
  await stubSpeech(page, { state: 'available', voices: false });
  await page.goto(`${recipe}/kochen`);
  await expect(page.locator('[data-voice-toggle]')).toBeVisible();
  await expect(page.locator('[data-voice-auto]')).toBeHidden();
});
