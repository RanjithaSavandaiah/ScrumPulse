import { test, expect, Page } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';
import { unlockScrumMaster } from './helpers';

const TRANSCRIPT = 'Anna, go ahead. Yesterday I finished the login page and today I will test it.';

/** The speech provider is an external service, so its three endpoints are answered here. */
async function openStandup(page: Page, reply: { status?: number; body?: object }): Promise<string[]> {
  const sent: string[] = [];
  await page.route('**/api/standup-scribe/status', route =>
    route.fulfill({ json: { transcriptionAvailable: true, draftingAvailable: true } }));
  await page.route('**/api/standup-scribe/auto-log', route => {
    sent.push(route.request().postDataJSON().transcript);
    return route.fulfill({ status: reply.status ?? 200, json: reply.body ?? {} });
  });

  await page.goto('/app', { waitUntil: 'domcontentloaded' });
  await unlockScrumMaster(page);
  await page.locator('.tab-btn', { hasText: 'Standup' }).first().click();
  await page.locator('.btn-voice-scribe').click();
  return sent;
}

async function pasteTranscript(page: Page, text: string): Promise<void> {
  await page.getByRole('button', { name: 'Paste a transcript instead' }).click();
  await page.locator('#transcript').fill(text);
}

test.describe('Voice standup', () => {
  test('is not offered to developers', async ({ page }) => {
    await page.request.post('/api/auth/join', { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' } });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await page.locator('.tab-btn', { hasText: 'Standup' }).first().click();

    await expect(page.locator('app-standup-feed')).toBeVisible();
    await expect(page.locator('.btn-voice-scribe')).toHaveCount(0);
    expect((await page.request.post('/api/standup-scribe/auto-log', { data: { transcript: TRANSCRIPT } })).status()).toBe(403);
  });

  test('will not record until the squad has been told', async ({ page }) => {
    await openStandup(page, {});
    const dialog = page.getByRole('dialog', { name: 'Log standup from the call' });

    await expect(dialog).toContainText('Groq');
    await expect(dialog.getByRole('button', { name: 'Choose what to share' })).toBeDisabled();
    await dialog.getByRole('checkbox').check();
    await expect(dialog.getByRole('button', { name: 'Choose what to share' })).toBeEnabled();

    await dialog.getByRole('button', { name: 'Close' }).click();
    await expect(dialog).toHaveCount(0);
  });

  test('names who was logged and who was not', async ({ page }) => {
    const sent = await openStandup(page, {
      body: { savedCount: 1, savedMemberNames: ['Anna'], skippedSpeakers: ['Visitor'], wasModelGenerated: true }
    });
    const dialog = page.getByRole('dialog');

    await pasteTranscript(page, 'Too short');
    await expect(dialog.getByRole('button', { name: 'Log standups' })).toBeDisabled();
    await page.locator('#transcript').fill(TRANSCRIPT);
    await dialog.getByRole('button', { name: 'Log standups' }).click();

    await expect(dialog).toContainText('Logged 1 standup');
    await expect(dialog).toContainText('Anna');
    await expect(dialog).toContainText('Not logged');
    await expect(dialog).toContainText('Visitor');
    expect(sent).toEqual([TRANSCRIPT]);

    await dialog.getByRole('button', { name: 'Done' }).click();
    await expect(dialog).toHaveCount(0);
  });

  test('explains when nobody could be matched', async ({ page }) => {
    await openStandup(page, {
      body: { savedCount: 0, savedMemberNames: [], skippedSpeakers: [], wasModelGenerated: false }
    });

    await pasteTranscript(page, TRANSCRIPT);
    await page.getByRole('button', { name: 'Log standups' }).click();

    await expect(page.getByRole('dialog')).toContainText('Nothing was logged');
    await expect(page.getByRole('dialog')).toContainText('assistant was unavailable');
  });

  test('keeps the transcript when saving fails', async ({ page }) => {
    await openStandup(page, { status: 500 });

    await pasteTranscript(page, TRANSCRIPT);
    await page.getByRole('button', { name: 'Log standups' }).click();

    await expect(page.getByRole('dialog').getByRole('alert')).toContainText('could not be logged');
    await expect(page.locator('#transcript')).toHaveValue(TRANSCRIPT);
  });
});
