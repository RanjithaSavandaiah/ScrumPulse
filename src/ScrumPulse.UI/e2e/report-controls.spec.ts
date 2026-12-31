import { test, expect, Page } from './test';
import { Squad, createSquad, openTab, toast } from './helpers';

test.describe('Reports', () => {
  let squad: Squad;

  test.beforeEach(async ({ page }) => {
    squad = await createSquad(page);
  });

  test('the report follows person and period', async ({ page }) => {
    const [anna, bob] = squad.members;
    const item = (title: string, assigneeId: string) =>
      squad.api('post', '/api/workitems', { title, type: 'Bug', storyPoints: 3, assigneeId, sprintId: squad.sprint.id });
    await item('For Anna', anna.id);
    await item('For Bob', bob.id);
    await openTab(page, 'Reports');
    const titles = page.locator('.preview-table-card').first().locator('.cell-title');
    const scope = (name: string) => page.locator('.scope-pill', { hasText: name }).click();
    const [from, to] = [page.locator('#execStartDateInput'), page.locator('#execEndDateInput')];

    await expect(titles).toHaveCount(2);
    await page.locator('#execMemberSelect').selectOption(anna.id);
    await expect(titles).toHaveText(['For Anna']);
    await page.locator('#execMemberSelect').selectOption('ALL');

    await page.locator('#execSprintSelect').selectOption('ALL');
    await expect(titles).toHaveCount(2);
    await scope('By Month');
    await page.locator('#execMonthSelect').selectOption({ index: 0 });
    await expect(page.locator('#execMonthSelect')).toHaveJSProperty('selectedIndex', 0);
    await scope('By Quarter');
    await page.locator('#execQuarterSelect').selectOption({ index: 0 });
    await expect(page.locator('#execQuarterSelect')).toHaveJSProperty('selectedIndex', 0);
    await scope('All Time');
    await expect(titles).toHaveCount(2);

    await scope('Custom dates');
    const days = async () => (Date.parse(await to.inputValue()) - Date.parse(await from.inputValue())) / 86_400_000;
    for (const [preset, length] of [['7d', 7], ['14d', 14], ['30d', 30]] as const) {
      await page.locator('.mini-preset', { hasText: preset }).click();
      await expect.poll(days).toBe(length);
    }
    await page.locator('.mini-preset', { hasText: 'This Month' }).click();
    await expect(from).toHaveValue(/-01$/);
    await page.locator('.mini-preset', { hasText: 'Sprint' }).click();
    await expect.poll(days).toBe(14);
    await from.fill('2020-01-01');
    await to.fill('2020-01-31');
    await expect(titles).toHaveCount(0);

    await scope('By Sprint');
    await expect(page.locator('#execSprintSelect')).toBeVisible();
  });

  test('two sprints can be compared, either way round', async ({ page }) => {
    await squad.api('post', '/api/sprints', { name: 'Sprint Zero', startDate: '2026-02-02', endDate: '2026-02-13', isActive: false, committedStoryPoints: 10 });
    await openTab(page, 'Reports');
    await page.getByRole('button', { name: 'Compare Sprints' }).click();
    const studio = page.locator('.comparison-studio-card');
    const [first, second] = [studio.locator('select').first(), studio.locator('select').last()];
    const names = studio.locator('.compare-metric-card').first().locator('.compare-val-label');

    await first.selectOption({ label: 'Sprint Zero' });
    await second.selectOption({ label: 'Sprint One' });
    await expect(names).toHaveText(['Sprint Zero', 'Sprint One']);
    await first.selectOption({ label: 'Sprint One' });
    await second.selectOption({ label: 'Sprint Zero' });
    await expect(names).toHaveText(['Sprint One', 'Sprint Zero']);

    const [response] = await Promise.all([page.waitForResponse(/\/compare/), studio.getByRole('button', { name: 'Recalculate' }).click()]);
    expect(response.ok()).toBeTruthy();
    await studio.locator('.btn-close').click();
    await expect(studio).toHaveCount(0);
  });

  test('the summary is copied, and the analysis can be refreshed', async ({ page, context }) => {
    await context.grantPermissions(['clipboard-read', 'clipboard-write']);
    await openTab(page, 'Reports');
    await page.getByRole('button', { name: 'Copy Summary' }).click();
    await expect(page.getByRole('button', { name: 'Summary Copied!' })).toBeVisible();
    expect(await page.evaluate(() => navigator.clipboard.readText())).toContain('### Standups');

    const [response] = await Promise.all([page.waitForResponse('**/api/aicoach/suggest'), page.getByRole('button', { name: 'Refresh AI Analysis' }).click()]);
    expect(response.ok()).toBeTruthy();
  });

  test('a summary that could not be copied does not say it was', async ({ page }) => {
    await page.addInitScript(() => {
      navigator.clipboard.writeText = () => Promise.reject(new Error('blocked'));
    });
    await openTab(page, 'Reports');
    await page.getByRole('button', { name: 'Copy Summary' }).click();
    await expect(toast(page)).toContainText('Summary Not Copied');
    await expect(page.getByRole('button', { name: 'Copy Summary' })).toBeVisible();
  });

  test('team growth recovers from an error and links to the work items', async ({ page }) => {
    let isDown = true;
    await page.route('**/api/team-performance/summary*', route => (isDown ? route.fulfill({ status: 503, json: { detail: 'Restarting' } }) : route.fallback()));
    await openTab(page, 'Team Performance');
    await expect(page.locator('app-team-performance .error-banner')).toContainText('Restarting');

    isDown = false;
    await page.locator('app-team-performance').getByRole('button', { name: 'Retry' }).click();
    await expect(page.locator('app-team-performance .error-banner')).toHaveCount(0);
    await expect(page.locator('app-team-performance .hero-grade-card, app-team-performance .no-data-card')).toBeVisible();
  });

  test('a squad without a sprint is told what is missing, and gets there with one click', async ({ page }) => {
    await squad.api('delete', `/api/sprints/${squad.sprint.id}`);
    await openTab(page, 'Team Performance');
    const empty = page.locator('.no-data-card');
    await expect(empty).toContainText('No completed sprints yet');
    const [response] = await Promise.all([page.waitForResponse('**/api/team-performance/summary*'), empty.getByRole('button', { name: 'Refresh' }).click()]);
    expect(response.ok()).toBeTruthy();

    await empty.getByRole('link', { name: /Go to work items/ }).click();
    await expect(page.locator('app-work-items')).toBeVisible();
  });

  test('the AI coach switches between person, sprint and company', async ({ page }) => {
    const old = await squad.api('post', '/api/sprints', { name: 'Sprint Zero', startDate: '2026-02-02', endDate: '2026-02-13', isActive: false });
    await openTab(page, 'AI Coach');
    const asked = (level: string) =>
      page.waitForRequest(request => request.url().endsWith('/api/aicoach/suggest') && request.postDataJSON().level === level).then(request => request.postDataJSON());
    const tier = (name: string | RegExp) => page.locator('.btn-tier', { hasText: name }).click();

    const [project] = await Promise.all([asked('Project'), tier(/^\s*Sprint/)]);
    expect(project.sprintId).toBe(squad.sprint.id);
    const [other] = await Promise.all([asked('Project'), page.getByTestId('sprint-select').selectOption(old.id)]);
    expect(other.sprintId).toBe(old.id);
    await Promise.all([asked('Company'), tier('All sprints')]);
    const [person] = await Promise.all([asked('Individual'), tier('One person')]);
    expect(person.teamMemberId).toBe(squad.members[0].id);
    await expect(page.locator('.insight-card')).toBeVisible();

    await page.locator('#copilotChatInput').fill('Which blockers are open?');
    await page.locator('#copilotChatInput').press('Enter');
    await expect(page.locator('.chat-message')).toHaveCount(3);
    await expect(page.locator('.chat-message').nth(1)).toContainText('Which blockers are open?');
  });
});

test.describe('Pull request screen', () => {
  test('a record needs a number, can be called off, and is deleted only after a question', async ({ page }) => {
    const squad = await createSquad(page);
    await openTab(page, 'Pull Requests');
    const dialog = page.locator('app-pr-metrics .modal-content');
    const open = () => page.getByTestId('log-pr-btn').click();
    for (const button of ['.close-btn', '.btn-secondary']) {
      await open();
      await dialog.locator(button).click();
      await expect(dialog).toHaveCount(0);
    }

    await open();
    await page.locator('#prAuthorSelect').selectOption(squad.members[1].id);
    await page.locator('#prSprintModalSelect').selectOption(squad.sprint.id);
    await page.locator('#prTitleInput').fill('Retry webhooks');
    await expect(dialog.locator('.btn-save')).toBeDisabled();
    await page.locator('#prNumberInput').fill('#12');
    await page.locator('#prTotalCommentsInput').fill('4');
    await page.locator('#prActionableCommentsInput').fill('1');
    await page.locator('#prReviewSummaryTextarea').fill('Missing tests');
    await page.locator('#prReviewStatusSelect').selectOption('Merged');
    await dialog.locator('.btn-save').click();
    const row = page.locator('.pr-table tr', { hasText: 'Retry webhooks' });
    await expect(row).toContainText(/#12.*Bob Lund.*4 comments.*1 actionable.*Merged/s);

    const confirm = page.locator('app-confirm-modal');
    await row.getByTitle('Remove Log').click();
    await confirm.getByRole('button', { name: 'Cancel' }).click();
    await expect(row).toBeVisible();
    await row.getByTitle('Remove Log').click();
    await confirm.getByRole('button', { name: 'Delete Record' }).click();
    await expect(row).toHaveCount(0);
  });

  test('a CSV file is imported, and every way out of the dialog works', async ({ page }) => {
    await createSquad(page);
    await openTab(page, 'Pull Requests');
    const dialog = page.locator('.import-modal-card');
    const open = () => page.getByTestId('import-pr-csv-btn').click();
    for (const close of [
      () => dialog.getByTitle('Close').click(),
      () => dialog.getByRole('button', { name: 'Cancel' }).click(),
      () => page.locator('app-pr-metrics .modal-backdrop').click({ position: { x: 5, y: 5 } })
    ]) {
      await open();
      await dialog.locator('.import-instructions').click();
      await close();
      await expect(dialog).toHaveCount(0);
    }

    await open();
    const [sample] = await Promise.all([page.waitForEvent('download'), dialog.getByRole('button', { name: /Download an example/ }).click()]);
    expect(sample.suggestedFilename()).toBe('example-pull-requests.csv');
    const csv = '"PR Number","Title","Author","Total Comments","Actionable Comments","Status"\n"#5","Cache prices","anna@example.com","3","2","Merged"\n"#6","By a stranger","who@example.com","1","0","Merged"\n';
    await page.getByTestId('pr-csv-file-input').setInputFiles({ name: 'prs.csv', mimeType: 'text/csv', buffer: Buffer.from(csv) });
    await expect(dialog.locator('.file-name')).toHaveText('prs.csv');
    await page.getByTestId('confirm-import-pr-csv-btn').click();

    const banner = page.getByTestId('pr-sync-success-banner');
    await expect(banner).toContainText('W.');
    await expect(page.locator('.pr-table')).toContainText('Pull request #5');
    await expect(page.locator('.pr-table')).not.toContainText('Cache prices');
    await banner.getByTitle('Dismiss').click();
    await expect(banner).toHaveCount(0);

    await page.getByTestId('sync-pr-azure-btn').click();
    const error = page.getByTestId('pr-sync-error-banner');
    await expect(error).toBeVisible();
    await error.getByTitle('Dismiss').click();
    await expect(error).toHaveCount(0);
  });
});

test.describe('Tech hub', () => {
  const confirm = (page: Page) => page.locator('app-confirm-modal');

  test('technical debt is logged with every detail, filtered, and removed from the dialog', async ({ page }) => {
    const squad = await createSquad(page);
    await openTab(page, 'Tech Debt');
    const dialog = page.locator('app-tech-debt-modal');
    const first = page.getByRole('button', { name: 'Add tech debt' });
    for (const close of [
      () => dialog.locator('.close-btn').click(),
      () => dialog.getByRole('button', { name: 'Cancel' }).click(),
      () => dialog.locator('.modal-backdrop').click({ position: { x: 5, y: 5 } })
    ]) {
      await first.click();
      await dialog.locator('.modal-title').click();
      await close();
      await expect(dialog).toHaveCount(0);
    }

    await first.click();
    await page.locator('#techDebtTitleInput').fill('Replace old date library');
    await page.locator('#techDebtSeveritySelect').selectOption({ index: 0 });
    const severity = await page.locator('#techDebtSeveritySelect option:checked').getAttribute('value');
    await page.locator('#techDebtHoursInput').fill('12');
    await page.locator('#techDebtStatusSelect').selectOption('InProgress');
    await page.locator('#techDebtAssigneeSelect').selectOption(squad.members[0].id);
    await page.locator('#techDebtPayoffSprintSelect').selectOption(squad.sprint.id);
    await page.locator('#techDebtDescriptionTextarea').fill('Two time zone bugs so far');
    await dialog.getByRole('button', { name: 'Log Tech Debt' }).click();
    const card = page.locator('.hub-card', { hasText: 'Replace old date library' });
    await expect(card).toContainText(new RegExp(`${severity}.*12h.*Anna Berg.*Sprint One`, 's'));

    for (const [filter, isShown] of [['Identified', false], ['In Progress', true], ['Resolved', false], ['All', true]] as const) {
      await page.locator('.hub-pill', { hasText: filter }).first().click();
      await expect(card).toHaveCount(isShown ? 1 : 0);
    }

    await card.locator('.card-title').click();
    await dialog.getByRole('button', { name: 'Delete Item' }).click();
    await confirm(page).getByRole('button', { name: 'Keep Item' }).click();
    await expect(card).toBeVisible();
    await card.locator('.card-title').click();
    await dialog.getByRole('button', { name: 'Delete Item' }).click();
    await confirm(page).locator('.btn-confirm-action').click();
    await expect(card).toHaveCount(0);
  });

  test('a tech talk is recorded with every detail and removed from the dialog', async ({ page }) => {
    const squad = await createSquad(page);
    await openTab(page, 'Tech Debt');
    const dialog = page.locator('app-tech-talk-modal');
    const first = page.getByRole('button', { name: 'Add a tech talk' });
    for (const close of [
      () => dialog.locator('.close-btn').click(),
      () => dialog.getByRole('button', { name: 'Cancel' }).click(),
      () => dialog.locator('.modal-backdrop').click({ position: { x: 5, y: 5 } })
    ]) {
      await first.click();
      await dialog.locator('.modal-title').click();
      await close();
      await expect(dialog).toHaveCount(0);
    }

    await first.click();
    await page.locator('#techTalkTopicInput').fill('Signals in practice');
    await page.locator('#techTalkPresenterSelect').selectOption(squad.members[1].id);
    await page.locator('#techTalkDateInput').fill('2026-12-01');
    await page.locator('#techTalkDurationSelect').selectOption('45');
    await page.locator('#techTalkSlidesUrlInput').fill('https://slides.example.com/signals');
    await page.locator('#techTalkTakeawaysTextarea').fill('Use computed');
    await dialog.getByRole('button', { name: 'Log Tech Talk' }).click();
    const card = page.locator('.talk-card', { hasText: 'Signals in practice' });
    await expect(card).toContainText(/Bob Lund.*45 mins.*Use computed/s);
    await expect(card.getByTitle('View Slides / Recording')).toHaveAttribute('href', 'https://slides.example.com/signals');

    await card.locator('.talk-topic').click();
    await dialog.getByRole('button', { name: 'Delete Session' }).click();
    await confirm(page).getByRole('button', { name: 'Keep Session' }).click();
    await card.locator('.talk-topic').click();
    await dialog.getByRole('button', { name: 'Delete Session' }).click();
    await confirm(page).locator('.btn-confirm-action').click();
    await expect(card).toHaveCount(0);
  });
});

test.describe('Azure DevOps board', () => {
  test('columns are mapped, and removing the connection can be called off', async ({ page }) => {
    const squad = await createSquad(page);
    await squad.api('put', '/api/board-connections', { organizationUrl: 'https://dev.azure.com/contoso', projectName: 'Delivery', isEnabled: true, personalAccessToken: 'not-a-real-token' });
    await openTab(page, 'Daily Standup');
    await page.goto('/app/board-connection', { waitUntil: 'domcontentloaded' });
    await expect(page.getByTestId('connection-status')).toContainText('contoso');

    await page.getByTestId('delete-connection').click();
    await page.getByTestId('delete-confirm-no').click();
    await expect(page.getByTestId('delete-confirm')).toHaveCount(0);

    const row = page.getByTestId('state-mapping').locator('.mapping-row').first();
    const column = (await row.locator('.board-state').innerText()).trim();
    await row.locator('select').selectOption('InQa');
    await page.getByTestId('save-connection').click();
    await expect(page.locator('.board-alert.is-success')).toBeVisible();
    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(page.locator('.mapping-row', { hasText: column }).first().locator('select')).toHaveValue('InQa');

    await page.getByTestId('delete-connection').click();
    await page.getByTestId('delete-confirm-yes').click();
    await expect(page.getByTestId('connection-status')).toContainText('No board connected');
  });
});

test.describe('Capturing a call', () => {
  /** A browser that shares a call and delivers one piece of recording at once. */
  async function shareCall(page: Page): Promise<void> {
    await page.addInitScript(() => {
      const sound = async () => new AudioContext().createMediaStreamDestination().stream;
      navigator.mediaDevices.getDisplayMedia = sound;
      navigator.mediaDevices.getUserMedia = sound;
      class Recorder {
        static isTypeSupported = () => true;
        state = 'inactive';
        ondataavailable: ((event: { data: Blob }) => void) | null = null;
        onerror = null;
        start(): void {
          this.state = 'recording';
          setTimeout(() => this.ondataavailable?.({ data: new Blob(['sound']) }), 50);
        }
        stop(): void {
          this.state = 'inactive';
        }
      }
      (window as unknown as Record<string, unknown>)['MediaRecorder'] = Recorder;
    });
    await page.route('**/api/standup-scribe/status', route => route.fulfill({ json: { transcriptionAvailable: true, draftingAvailable: true } }));
    await page.route('**/api/standup-scribe/transcribe', route => route.fulfill({ json: { text: 'Anna: yesterday I fixed the login page.' } }));
  }

  test('the standup is recorded, transcribed and can be stopped and resumed', async ({ page }) => {
    await shareCall(page);
    await createSquad(page);
    await openTab(page, 'Daily Standup');
    await page.locator('.btn-voice-scribe').click();
    const dialog = page.getByRole('dialog', { name: 'Log standup from the call' });
    await dialog.getByRole('checkbox').check();
    await dialog.getByRole('button', { name: 'Choose what to share' }).click();

    await expect(dialog.locator('.recording-indicator')).toBeVisible();
    await expect(page.locator('#transcript')).toHaveValue('Anna: yesterday I fixed the login page.');
    await dialog.getByRole('button', { name: 'Stop capture' }).click();
    await expect(dialog.locator('.recording-indicator')).toHaveCount(0);
    await dialog.getByRole('button', { name: 'Start capture' }).click();
    await expect(dialog.locator('.recording-indicator')).toBeVisible();

    await dialog.locator('.lead').click();
    // A click next to the dialog would lose the recording, so only the button closes it.
    await page.locator('.modal-backdrop').click({ position: { x: 5, y: 5 } });
    await expect(dialog).toBeVisible();
    await dialog.getByRole('button', { name: 'Close' }).click();
    await expect(dialog).toHaveCount(0);
  });

  test('the bar at the bottom types what is said into the chosen field', async ({ page }) => {
    await shareCall(page);
    await createSquad(page);
    await openTab(page, 'Daily Standup');
    await page.getByRole('button', { name: 'Log My Standup' }).click();
    await page.locator('#standupYesterdaySummary').focus();

    await page.locator('.voice-bar').getByRole('button', { name: 'Capture call' }).click();
    await page.getByRole('dialog').getByRole('button', { name: 'I have told the squad' }).click();

    await expect(page.locator('.voice-bar')).toContainText('Capturing call');
    await expect(page.locator('#standupYesterdaySummary')).toHaveValue(/fixed the login page/);
    await page.locator('.voice-bar').getByRole('button', { name: 'Stop' }).click();
    await expect(page.locator('.voice-bar')).toContainText('Voice to text');
  });
});

test.describe('Public tools and entrances', () => {
  test('every field of the calculators changes the answer', async ({ page }) => {
    await page.route(/googlesyndication\.com/, route => route.fulfill({ contentType: 'text/javascript', body: '' }));

    await page.goto('/tools/cycle-time-percentiles', { waitUntil: 'load' });
    await page.getByTestId('durations').fill('2, 2, 2, 4, 10');
    await expect(page.getByTestId('average')).toHaveText('4');

    await page.goto('/tools/sprint-capacity', { waitUntil: 'load' });
    const capacity = page.getByTestId('capacity');
    for (const field of await page.locator('app-sprint-capacity input[type=number]').all()) {
      const before = await capacity.innerText();
      await field.fill(String(Number(await field.inputValue()) + 1));
      await expect(capacity).not.toHaveText(before);
    }

    await page.goto('/tools/sprint-forecast', { waitUntil: 'load' });
    const result = page.locator('app-sprint-forecast');
    await expect(result).toContainText('about 14 weeks');
    await page.getByTestId('weeks').fill('3');
    await expect(result).toContainText('about 21 weeks');
  });

  test('both buttons on the home page open the app', async ({ page }) => {
    await page.route(/googlesyndication\.com/, route => route.fulfill({ contentType: 'text/javascript', body: '' }));
    for (const index of [0, 1]) {
      await page.goto('/', { waitUntil: 'load' });
      await page.locator('app-landing .hero-actions a', { hasText: 'Open the app' }).nth(index).click();
      await expect(page.locator('app-dashboard')).toBeVisible();
    }
  });
});
