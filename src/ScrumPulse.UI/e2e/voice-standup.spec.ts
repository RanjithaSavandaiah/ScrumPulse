import { test, expect, Page } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';
import { Squad, createSquad, openTab } from './helpers';

const TRANSCRIPT = 'Anna, go ahead. Yesterday I finished the login page and today I will test it.';

/** The provider is an external service, so its answers are given here. Saving is real. */
async function openStandup(page: Page, suggest: (squad: Squad) => { status?: number; body?: object }): Promise<{ squad: Squad; sent: string[] }> {
  const squad = await createSquad(page);
  const sent: string[] = [];
  await page.route('**/api/standup-scribe/status', route =>
    route.fulfill({ json: { transcriptionAvailable: true, draftingAvailable: true } }));
  await page.route('**/api/standup-scribe/draft', route => {
    sent.push(route.request().postDataJSON().transcript);
    const { status, body } = suggest(squad);
    return route.fulfill({ status: status ?? 200, json: { drafts: [], unmatchedSpeakers: [], wasModelGenerated: true, ...body } });
  });

  await openTab(page, 'Daily Standup');
  await page.locator('.btn-voice-scribe').click();
  return { squad, sent };
}

async function suggestUpdates(page: Page): Promise<void> {
  await page.getByRole('button', { name: 'Paste a transcript instead' }).click();
  await page.locator('#transcript').fill(TRANSCRIPT);
  await page.getByRole('button', { name: 'Suggest updates' }).click();
}

test.describe('Voice standup', () => {
  test('is not offered to developers', async ({ page }) => {
    await page.request.post('/api/auth/join', { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' } });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await page.locator('.tab-btn', { hasText: 'Standup' }).first().click();

    await expect(page.locator('app-standup-feed')).toBeVisible();
    await expect(page.locator('.btn-voice-scribe')).toHaveCount(0);
    expect((await page.request.post('/api/standup-scribe/draft', { data: { transcript: TRANSCRIPT } })).status()).toBe(403);
    expect((await page.request.post('/api/standup-scribe/save', { data: { standups: [{ teamMemberId: crypto.randomUUID(), todayPlan: 'x' }] } })).status()).toBe(403);
  });

  test('will not record until the squad has been told', async ({ page }) => {
    await openStandup(page, () => ({}));
    const dialog = page.getByRole('dialog', { name: 'Log standup from the call' });

    await expect(dialog).toContainText('Groq');
    await expect(dialog.getByRole('button', { name: 'Choose what to share' })).toBeDisabled();
    await dialog.getByRole('checkbox').check();
    await expect(dialog.getByRole('button', { name: 'Choose what to share' })).toBeEnabled();

    await page.locator('.modal-backdrop').click({ position: { x: 5, y: 5 } });
    await expect(dialog).toHaveCount(0);
  });

  test('saves nothing before it was checked, and then what was corrected', async ({ page }) => {
    const { squad, sent } = await openStandup(page, ({ members }) => ({
      body: {
        drafts: [
          { teamMemberId: members[0].id, yesterdaySummary: 'Finished the log in page', todayPlan: 'Test it', blockersText: null, confidence: 0.9 },
          { teamMemberId: members[0].id, yesterdaySummary: '', todayPlan: '', blockersText: 'No access to staging', confidence: 0.3 },
          { teamMemberId: members[1].id, yesterdaySummary: 'Said good morning', todayPlan: '', blockersText: null, confidence: 0.6 }
        ],
        unmatchedSpeakers: ['Visitor']
      }
    }));
    const dialog = page.getByRole('dialog');
    const update = (position: number) => dialog.getByRole('group', { name: `Update ${position}` });

    await page.getByRole('button', { name: 'Paste a transcript instead' }).click();
    await page.locator('#transcript').fill('Too short');
    await expect(dialog.getByRole('button', { name: 'Suggest updates' })).toBeDisabled();
    await page.locator('#transcript').fill(TRANSCRIPT);
    await dialog.getByRole('button', { name: 'Suggest updates' }).click();

    await expect(dialog).toContainText('Visitor');
    await expect(update(1)).not.toContainText('Check who said this');
    await expect(update(2)).toContainText('Check who said this');
    expect(await squad.api('get', '/api/standups')).toEqual([]);

    await update(3).getByLabel('Person').selectOption('');
    await dialog.getByRole('button', { name: 'Save 2 updates' }).click();
    await expect(dialog.getByRole('alert')).toContainText('same person');

    await update(2).getByLabel('Person').selectOption({ label: 'Bob Lund' });
    await update(1).getByLabel('Yesterday').fill('Finished the login page');
    await dialog.getByRole('button', { name: 'Back to the transcript' }).click();
    await expect(page.locator('#transcript')).toHaveValue(TRANSCRIPT);
    await dialog.getByRole('button', { name: 'Suggest updates' }).click();
    await update(3).getByLabel('Person').selectOption('');
    await update(2).getByLabel('Person').selectOption({ label: 'Bob Lund' });
    await update(1).getByLabel('Yesterday').fill('Finished the login page');
    await dialog.getByRole('button', { name: 'Save 2 updates' }).click();

    await expect(dialog).toContainText('Saved 2 updates');
    expect(sent).toEqual([TRANSCRIPT, TRANSCRIPT]);
    await dialog.getByRole('button', { name: 'Done' }).click();
    await expect(dialog).toHaveCount(0);

    const feed = page.locator('app-standup-feed');
    await expect(feed).toContainText('Finished the login page');
    await expect(feed).toContainText('No access to staging');
    await expect(feed.locator('.energy-badge')).toHaveCount(0);
  });

  test('explains when there is nothing to check', async ({ page }) => {
    await openStandup(page, () => ({ body: { wasModelGenerated: false } }));

    await suggestUpdates(page);

    await expect(page.getByRole('dialog')).toContainText('Nothing was saved');
    await expect(page.getByRole('dialog')).toContainText('assistant was unavailable');
  });

  test('keeps the transcript when it cannot be split', async ({ page }) => {
    await openStandup(page, () => ({ status: 500 }));

    await suggestUpdates(page);

    await expect(page.getByRole('dialog').getByRole('alert')).toContainText('could not be split');
    await expect(page.locator('#transcript')).toHaveValue(TRANSCRIPT);
  });
});
