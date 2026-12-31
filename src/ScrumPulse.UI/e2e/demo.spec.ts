import { test, expect, Page } from './test';
import { toast } from './helpers';

/** What each step of the tour promises has to be on the screen it opens. */
const ON_SCREEN: Record<string, string[]> = {
  'A sprint with several problems': ['Sprint 24', 'Refund to a gift card'],
  'The same problem comes back': ['Blockers stay open too long'],
  'Work in every stage': ['Confirmation is sent twice', 'Pay by invoice as a company', 'Cancel an order within an hour', 'Choose a shop for the pick-up'],
  'Pull requests of every kind': ['Try a second payment provider', 'Iron Man'],
  'One late answer, one still in time': ['May a refund go to a gift card?', 'The invoice service refuses every call'],
  'Somebody is away': ['Hulk', 'Family visit', 'Moving house', 'Not approved', 'Regional holiday'],
  'A standup by voice': ['Log standup by voice', 'Spider-Man'],
  'Good figures, tired person': ['Spider-Man', 'I am tired'],
  'What Spider-Man sees himself': ['code'],
  'From a weak start to a good squad': ['Sprint 19', 'Sprint 23', 'B+'],
  'A squad where all goes well': ['A+', 'Search 7'],
  'Nothing to measure yet': ['No completed sprints yet'],
  'Fair figures for developers': ['Iron Man', 'Ms. Marvel'],
  'An opinion without a name': ['I don\'t dare to say when it is too much', 'Name one person at legal we can call'],
  'Debt with a plan': ['Two ways to calculate a price', 'How a return works'],
  'Thanks that stay': ['The client called the returns the easiest they have seen.'],
  'Somebody without a squad': ['Winter Soldier'],
  'AI that shows its sources': ['answers without AI'],
  'Reports for management': ['Sprint 24'],
  'A board as it is in real life': ['https://dev.azure.com/example-shop'],
  'A file when there is no token': ['Columns to include', 'Iteration Path']
};

async function startDemo(page: Page): Promise<void> {
  await page.goto('/demo', { waitUntil: 'domcontentloaded' });
  await page.waitForURL('**/app');
  await expect(page.locator('.demo-banner')).toBeVisible();
  await expect(page.locator('#squadSelect')).not.toHaveValue('');
}

async function open(page: Page, scenario: string): Promise<void> {
  await page.getByRole('button', { name: 'What to look at' }).click();
  await page.getByRole('dialog', { name: 'What to look at' }).getByRole('button', { name: scenario }).click();
  await expect(page.getByTestId('demo-step')).toContainText(scenario);
}

test.describe('Demo', () => {
  test('the tour shows on every screen what it promises', async ({ page }) => {
    test.setTimeout(150_000);
    await startDemo(page);
    await open(page, 'A sprint with several problems');
    const main = page.locator('main').first();
    const report = page.frameLocator('app-developer-report iframe').locator('body');

    for (const [position, [title, texts]] of Object.entries(ON_SCREEN).entries()) {
      await test.step(title, async () => {
        if (title === 'An opinion without a name') await main.getByRole('button', { name: 'Sprint 23' }).click();
        const place = title === 'Fair figures for developers' ? report : main;
        await expect(page.getByTestId('demo-step')).toContainText(`${position + 1} of ${Object.keys(ON_SCREEN).length}: ${title}`);
        for (const text of texts) await expect.soft(place, title).toContainText(text);
        const tab = page.locator('.active-tab');
        if (await tab.count()) await expect.soft(tab, `the tab of ${title}`).toBeInViewport({ ratio: 1 });
      });
      if (position < Object.keys(ON_SCREEN).length - 1) await page.getByTestId('demo-step').getByRole('button', { name: 'Next' }).click();
    }

    await page.getByTestId('demo-step').getByRole('button', { name: 'Back' }).click();
    await page.getByTestId('demo-step').getByRole('button', { name: 'End tour' }).click();
    await expect(page.getByTestId('demo-step')).toHaveCount(0);
  });

  test('changes stay for this tab, and are gone after closing it', async ({ page, context }) => {
    await startDemo(page);
    await page.locator('.tab-btn', { hasText: 'Daily Standup' }).click();
    await page.getByRole('button', { name: 'Log My Standup' }).click();
    await page.locator('#standupYesterdaySummary').fill('Tried the demo');
    await page.locator('#standupTodayPlan').fill('Try more');
    await page.getByRole('button', { name: 'Submit Standup' }).click();
    await expect(toast(page)).toBeVisible();
    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-standup-feed')).toContainText('Tried the demo');
    await page.close();

    const next = await context.newPage();
    await startDemo(next);
    await next.locator('.tab-btn', { hasText: 'Daily Standup' }).click();
    await expect(next.locator('app-standup-feed')).toContainText('Spider-Man');
    await expect(next.locator('app-standup-feed')).not.toContainText('Tried the demo');
  });

  test('can be started over, and starts by itself when the server has ended it', async ({ page }) => {
    await startDemo(page);
    const id = () => page.evaluate(() => (JSON.parse(sessionStorage.getItem('scrumpulse.demo') ?? '{}').id ?? '') as string);
    const first = await id();
    await page.getByRole('button', { name: 'Start over' }).click();
    await expect.poll(async () => ![first, ''].includes(await id())).toBe(true);
    await expect(page.locator('#squadSelect')).not.toHaveValue('');

    const second = await id();
    await page.request.delete('/api/demo', { headers: { 'X-Demo': second } });
    await page.getByTitle('Refresh Data').click();
    await expect.poll(async () => ![second, ''].includes(await id())).toBe(true);
    await page.waitForURL('**/app');
    await expect(page.locator('.demo-banner')).toBeVisible();
  });

  test('the list can be closed, and the example of the pull requests imported', async ({ page }) => {
    await startDemo(page);
    const list = page.getByRole('dialog', { name: 'What to look at' });
    for (const close of [
      () => list.getByRole('button', { name: 'Close', exact: true }).click(),
      () => page.locator('.modal-backdrop').click({ position: { x: 5, y: 5 } })
    ]) {
      await page.getByRole('button', { name: 'What to look at' }).click();
      await close();
      await expect(list).toHaveCount(0);
    }

    await page.locator('.tab-btn', { hasText: 'Pull Requests' }).click();
    await page.getByTestId('import-pr-csv-btn').click();
    await page.getByRole('button', { name: 'Use the example' }).click();
    await expect(page.locator('.import-modal-card .file-name')).toHaveText('example-pull-requests.csv');
    await page.getByTestId('confirm-import-pr-csv-btn').click();
    await expect(page.getByTestId('pr-sync-success-banner')).toBeVisible();
  });

  test('says when it cannot be started', async ({ page }) => {
    let isBusy = true;
    await page.route('**/api/demo', route => (isBusy ? route.fulfill({ status: 429, json: {} }) : route.continue()));
    await page.goto('/demo');
    await expect(page.getByRole('alert')).toContainText('could not be started');
    isBusy = false;
    await page.getByRole('button', { name: 'Try again' }).click();
    await page.waitForURL('**/app');
  });

  test('a voice standup, the board and a file work without anything of your own', async ({ page }) => {
    await startDemo(page);
    await open(page, 'A standup by voice');
    await page.locator('.btn-voice-scribe').click();
    const dialog = page.getByRole('dialog');
    await dialog.getByRole('button', { name: 'Use the prepared transcript' }).click();
    await dialog.getByRole('button', { name: 'Suggest updates' }).click();
    await expect(dialog).toContainText('Loki');
    await expect(dialog.getByText('Check who said this')).toHaveCount(1);
    await dialog.getByRole('button', { name: 'Save 3 updates' }).click();
    await expect(dialog).toContainText('Saved 3 updates');
    await dialog.getByRole('button', { name: 'Done' }).click();

    await open(page, 'A board as it is in real life');
    await page.getByTestId('sync-now').click();
    await expect(page.getByTestId('sync-result')).toContainText('Waiting for customer');

    await page.getByRole('button', { name: 'Use the example' }).click();
    await expect(page.getByTestId('columns-left-out')).toContainText('Description');
    await expect(page.getByTestId('unknown-people')).toContainText('Loki');
    await page.getByTestId('confirm-import').click();
    await expect(page.getByTestId('sync-result')).toContainText('4');

    await open(page, 'AI that shows its sources');
    await page.locator('#copilotChatInput').fill('How is the health score calculated?');
    await page.locator('#copilotChatInput').press('Enter');
    await expect(page.locator('.messages-area')).toContainText('Average standup energy score');
  });
});

test('An import says which columns it needs, and what is missing in a file', async ({ page }) => {
  await startDemo(page);
  await page.goto('/app/board-connection');
  const help = page.getByTestId('import-columns');
  await expect(help.getByRole('row')).toHaveCount(13);
  await expect(help.getByRole('row', { name: /^ID/ })).toContainText('Required');
  const download = page.waitForEvent('download');
  await help.getByRole('button', { name: 'Download an example' }).click();
  expect((await download).suggestedFilename()).toBe('example-work-items.csv');

  await page.getByTestId('import-file').setInputFiles({ name: 'x.csv', mimeType: 'text/csv', buffer: Buffer.from('ID,Title,State\n1,A,Active\n') });
  await expect(page.getByTestId('columns-missing')).toContainText('Story Points (Velocity, and delivered against committed)');
});
