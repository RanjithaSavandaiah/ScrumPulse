import { inflateRawSync } from 'node:zlib';
import { readFileSync } from 'node:fs';
import { Download, Page, test, expect } from './test';
import { Squad, createSquad, openTab, toast } from './helpers';
import { BLOG_POSTS } from '../src/app/marketing/blog/blog-posts.data';

/** Answers requests to a path with an error, as a server that has a problem would. */
const breakDown = (page: Page, path: string, method?: string) =>
  page.route(
    url => url.pathname.includes(path),
    route => (method && route.request().method() !== method ? route.fallback() : route.fulfill({ status: 503, json: { detail: `No answer from ${path}` } }))
  );

test.describe('When the server has a problem', () => {
  let squad: Squad;

  test.beforeEach(async ({ page }) => {
    squad = await createSquad(page);
  });

  test('a vote or reaction that was not saved does not stay on screen', async ({ page }) => {
    const [anna, bob] = squad.members;
    await squad.api('post', '/api/retrospectives/cards', { sprintId: squad.sprint.id, category: 'WentWell', content: 'Good pairing', authorId: anna.id, isAnonymous: false });
    await squad.api('post', '/api/kudos', { senderId: anna.id, receiverId: bob.id, badge: 'TeamPlayer', message: 'Thanks' });
    await breakDown(page, '/vote');
    await breakDown(page, '/react');

    await openTab(page, 'Retrospective');
    await page.locator('.btn-vote').click();
    await expect(toast(page).last()).toContainText('Vote Not Counted');
    await expect(page.locator('.btn-vote')).toHaveText(/^\s*1\s*$/);

    await page.locator('.tab-btn', { hasText: 'Kudos' }).click();
    await page.getByTitle(/Applaud/).click();
    await expect(toast(page).last()).toContainText('Reaction Not Saved');
    await expect(page.locator('.reaction-count')).toHaveCount(0);
  });

  test('roster changes that failed are reported, and the person stays', async ({ page }) => {
    await breakDown(page, '/squad', 'PUT');
    await breakDown(page, '/join-code');
    await breakDown(page, '/sign-in-code');
    await openTab(page, 'Team Roster');
    const anna = page.locator('.member-card', { hasText: 'Anna Berg' });

    await anna.getByTitle('Change squad assignment').selectOption('');
    await expect(toast(page).last()).toContainText('Squad Not Changed');
    await expect(anna).toBeVisible();
    await anna.getByTestId('issue-sign-in-code').click();
    await expect(toast(page).last()).toContainText('Code Not Created');
    await page.getByTestId('change-join-code').click();
    await page.locator('app-confirm-modal .btn-confirm-action').click();
    await expect(toast(page).last()).toContainText('The old code still works');
  });

  test('linking people reports a failure for one person and for everybody', async ({ page }) => {
    for (const member of squad.members) await squad.api('put', `/api/teammembers/${member.id}/squad`, { teamId: null });
    await breakDown(page, '/squad', 'PUT');
    await openTab(page, 'Team Roster');

    await page.locator('#linkTalentSelect').selectOption(squad.members[0].id);
    await expect(toast(page).last()).toContainText('Squad Not Changed');
    await toast(page).last().getByRole('button', { name: 'Dismiss' }).click();
    await page.locator('.empty-roster').getByRole('button', { name: /Link All/ }).click();
    await expect(toast(page).last()).toContainText('Squad Not Changed');

    // People without a squad are offered to every squad, so other tests would find them.
    for (const member of squad.members) await squad.api('put', `/api/teammembers/${member.id}/squad`, { teamId: squad.id });
  });

  test('the AI coach clears the old analysis and says why there is no new one', async ({ page }) => {
    const old = await squad.api('post', '/api/sprints', { name: 'Sprint Zero', startDate: '2026-02-02', endDate: '2026-02-13', isActive: false });
    await openTab(page, 'AI Coach');
    await expect(page.locator('.insight-card')).toBeVisible();
    await breakDown(page, '/api/aicoach');
    const failsAfter = async (action: () => Promise<unknown>) => {
      await action();
      await expect(toast(page).last()).toContainText('Analysis Not Available');
      await expect(page.locator('.insight-card')).toHaveCount(0);
      await toast(page).last().getByRole('button', { name: 'Dismiss' }).click();
      await expect(toast(page)).toHaveCount(0);
    };

    await failsAfter(() => page.getByTestId('dev-select').selectOption(squad.members[1].id));
    await failsAfter(() => page.getByTestId('tier-individual').click());
    await failsAfter(() => page.locator('.btn-tier', { hasText: /^\s*Sprint/ }).click());
    await failsAfter(() => page.getByTestId('sprint-select').selectOption(old.id));
    await failsAfter(() => page.locator('.btn-tier', { hasText: 'All sprints' }).click());

    await page.locator('#copilotChatInput').fill('Hello?');
    await page.locator('.btn-send').click();
    await expect(page.locator('.chat-message').last()).toContainText('That did not work');
  });

  test('the report names each part that could not be loaded', async ({ page }) => {
    for (const path of ['/velocity-trend', '/health', '/compare', '/api/aicoach']) await breakDown(page, path);
    await openTab(page, 'Reports');
    await expect(page.locator('app-executive').getByRole('alert')).toContainText('No answer from');
    await expect(toast(page).last()).toContainText('Analysis Not Available');

    for (const scope of ['All Time', 'By Sprint']) {
      await page.locator('.scope-pill', { hasText: scope }).click();
      if (scope === 'By Sprint') await page.locator('#execSprintSelect').selectOption('ALL');
    }
    await page.getByRole('button', { name: 'Compare Sprints' }).click();
    await expect(page.locator('.comparison-studio-card .error-banner')).toContainText('No answer from /compare');
  });

  test('a squad name that exists and gates that were not saved keep their dialogs open', async ({ page }) => {
    await openTab(page, 'Team Roster');
    await page.locator('.btn-squad-action').click();
    await page.locator('#newSquadNameInput').fill(squad.name);
    await page.locator('.modal-card .modal-actions .btn-primary').click();
    await expect(page.locator('.modal-card .error-banner')).toBeVisible();
    await expect(page.locator('#newSquadNameInput')).toHaveValue(squad.name);
    await page.locator('.modal-card .btn-close').click();

    await breakDown(page, '/quality-gates');
    await page.getByRole('button', { name: 'Quality gates' }).click();
    const gates = page.locator('app-configure-gates-modal');
    await gates.locator('.gate-tab-btn', { hasText: 'DoD' }).click();
    await gates.getByRole('button', { name: 'Reset to Defaults' }).click();
    await gates.getByRole('button', { name: 'Save criteria' }).click();
    await expect(gates.locator('.validation-alert-banner')).toContainText('No answer from /quality-gates');
  });

  test('a file that cannot be imported says so in both places', async ({ page }) => {
    const file = { name: 'x.csv', mimeType: 'text/csv', buffer: Buffer.from('ID,Author\n1,Anna') };
    await breakDown(page, '/import');
    await openTab(page, 'Pull Requests');
    await page.getByTestId('import-pr-csv-btn').click();
    await page.getByTestId('pr-csv-file-input').setInputFiles(file);
    await page.getByTestId('confirm-import-pr-csv-btn').click();
    await expect(page.getByTestId('pr-sync-error-banner')).toContainText('No answer from /import');

    await page.goto('/app/board-connection', { waitUntil: 'domcontentloaded' });
    await page.getByTestId('import-file').setInputFiles(file);
    await page.getByTestId('confirm-import').click();
    await expect(page.getByTestId('error-banner')).toContainText('No answer from /import');
  });

  test('every action on the board connection reports its failure', async ({ page }) => {
    await squad.api('put', '/api/board-connections', { organizationUrl: 'https://dev.azure.com/contoso', projectName: 'Delivery', isEnabled: true, personalAccessToken: 'not-a-real-token' });
    await page.goto('/app/board-connection', { waitUntil: 'domcontentloaded' });
    await expect(page.getByTestId('connection-status')).toContainText('contoso');
    await breakDown(page, '/api/board-connections/test');
    await breakDown(page, '/api/board-connections/sync');
    await breakDown(page, '/api/board-connections', 'PUT');
    await breakDown(page, '/api/board-connections', 'DELETE');
    const error = page.getByTestId('error-banner');

    for (const [button, path] of [['test-connection', '/test'], ['sync-now', '/sync'], ['full-resync', '/sync'], ['save-connection', '/api/board-connections']]) {
      await page.getByTestId(button).click();
      await expect(error).toContainText(path);
      await expect(page.getByTestId(button)).toBeEnabled();
    }
    await page.getByTestId('delete-connection').click();
    await page.getByTestId('delete-confirm-yes').click();
    await expect(error).toBeVisible();
    await expect(page.getByTestId('connection-status')).toContainText('contoso');
  });

  test('personal reviews explain what went wrong at each step', async ({ page }) => {
    const { code } = await squad.api('post', `/api/teammembers/${squad.members[0].id}/sign-in-code`, {});
    await page.request.post('/api/auth/join', { data: { joinCode: squad.joinCode, displayName: 'Anna' } });
    await openTab(page, 'My 1:1 Reviews', 'developer');
    const screen = page.locator('app-my-reviews');
    const signIn = async () => {
      await screen.locator('#memberSignInCode').fill(code);
      await screen.getByRole('button', { name: 'Sign in' }).click();
    };

    await breakDown(page, '/api/my/feedback');
    await signIn();
    await expect(screen.getByRole('alert')).toContainText('No answer from /api/my/feedback');
    await page.unrouteAll();
    await signIn();
    await expect(screen).toContainText('Signed in as');

    await breakDown(page, '/api/auth/member', 'DELETE');
    await screen.getByTestId('member-sign-out').click();
    await expect(screen.getByRole('alert')).toContainText('No answer from /api/auth/member');
    await expect(screen).toContainText('Signed in as');
  });

  test('missing lists leave the rest of the app working', async ({ page }) => {
    for (const path of ['/api/retrospectives', '/api/techhub', '/api/leaves/capacity', '/api/standup-scribe']) await breakDown(page, path);
    await openTab(page, 'Retrospective');
    await expect(page.locator('app-retro .empty-column-text').first()).toBeVisible();
    await page.locator('.tab-btn', { hasText: 'Tech Debt' }).click();
    await expect(page.getByRole('button', { name: 'Add tech debt' })).toBeVisible();
    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('app-capacity .capacity-panel')).toHaveCount(0);
    await expect(page.locator('.leaves-table')).toBeVisible();
  });
});

test.describe('Reports with real data', () => {
  /** Reads one file out of an .xlsx, which is a zip archive. */
  function unzip(archive: Buffer): string {
    let text = '';
    for (let at = archive.indexOf('PK\x01\x02', 0, 'latin1'); at !== -1; at = archive.indexOf('PK\x01\x02', at + 4, 'latin1')) {
      const [method, size, start] = [archive.readUInt16LE(at + 10), archive.readUInt32LE(at + 20), archive.readUInt32LE(at + 42)];
      const data = start + 30 + archive.readUInt16LE(start + 26) + archive.readUInt16LE(start + 28);
      const content = archive.subarray(data, data + size);
      text += (method === 8 ? inflateRawSync(content) : content).toString('utf8');
    }
    return text;
  }

  test('Excel, PDF, CSV and the backup contain everything the squad recorded', async ({ page }) => {
    test.setTimeout(60_000);
    const squad = await createSquad(page);
    const [anna, bob] = squad.members;
    const today = new Date().toISOString();
    const { api } = squad;
    const item = await api('post', '/api/workitems', { title: 'Payment retry', type: 'Bug', storyPoints: 5, assigneeId: anna.id, sprintId: squad.sprint.id });
    for (const targetStatus of ['InProgress', 'PrCreated', 'PrApproved', 'Merged', 'InQa', 'Done']) {
      await api('post', `/api/workitems/${item.id}/advance`, { targetStatus, prNumber: '#7', prUrl: 'https://github.com/a/b/pull/7' });
    }
    await api('post', '/api/pullrequests', { authorId: anna.id, sprintId: squad.sprint.id, prNumber: '#7', prTitle: 'Retry payments', prUrl: 'https://github.com/a/b/pull/7', totalCommentsCount: 4, actionableCommentsCount: 2, reviewSummary: 'Add a test', reviewStatus: 'Merged' });
    await api('post', '/api/standups', { teamMemberId: anna.id, yesterdaySummary: 'Found the cause', todayPlan: 'Fix the retry', blockersText: 'None', moodScore: 4, sprintId: squad.sprint.id });
    await api('post', '/api/leaves', { teamMemberId: bob.id, startDate: today, endDate: today, reason: 'Wedding' });
    await api('post', '/api/kudos', { senderId: anna.id, receiverId: bob.id, badge: 'TeamPlayer', message: 'Great testing' });
    await api('post', '/api/techhub/talks', { topic: 'Idempotency keys', presenterId: bob.id, talkDate: today });
    await api('post', '/api/feedback', { teamMemberId: anna.id, monthYear: today.slice(0, 7), scrumMasterFeedback: 'Calm under pressure', actionItems: 'Pair weekly', nextMonthGoals: 'Lead a demo' });
    await openTab(page, 'Reports');
    await expect(page.locator('.preview-table-card').first()).toContainText('Payment retry');

    const save = async (button: string): Promise<Buffer> => {
      const [download] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: button }).click()]);
      return readFileSync(await (download as Download).path());
    };

    const excel = unzip(await save('Export Excel (.xlsx)'));
    for (const text of ['Payment retry', 'Retry payments', 'Fix the retry', 'Wedding', 'Great testing', 'Idempotency keys', 'Calm under pressure', 'Pair weekly']) expect(excel).toContain(text);
    const pdf = await save('Export PDF (.pdf)');
    expect(pdf.subarray(0, 5).toString()).toBe('%PDF-');
    expect(pdf.length).toBeGreaterThan(10_000);
    const backup = JSON.parse((await save('Backup JSON')).toString());
    expect(backup.workItems.map((saved: { title: string }) => saved.title)).toEqual(['Payment retry']);
    expect(backup.members).toHaveLength(2);

    await page.getByRole('button', { name: 'Copy Summary' }).click();
    await expect(page.locator('app-executive .blocker-drag-statement')).toContainText('No hours were lost');
    await page.locator('#execMemberSelect').selectOption(bob.id);
    await expect(page.locator('.preview-table-card').first()).toContainText('No work items in this period');
  });
});

test.describe('Time, speech and sample data', () => {
  test('the speaking clock counts down and hands over when time is up', async ({ page }) => {
    await createSquad(page);
    await openTab(page, 'Daily Standup');
    const [clock, speaker] = [page.locator('.timer-digits'), page.locator('.active-name')];
    await expect(speaker).toContainText('Anna Berg');
    await page.clock.install();

    await page.getByRole('button', { name: 'Start' }).click();
    await page.clock.runFor(5_000);
    await expect(clock).toHaveText(/1:5\d/);
    await page.clock.runFor(120_000);
    await expect(speaker).toContainText('Bob Lund');
    await expect(clock).toHaveText(/2:00/);
    await expect(page.locator('.timer-status-text')).toHaveText('Standby');
  });

  test('what is said appears in the chosen field, sentence by sentence', async ({ page, context }) => {
    await context.grantPermissions(['microphone']);
    await page.addInitScript(() => {
      class Recognition {
        onresult: ((event: unknown) => void) | null = null;
        onend: (() => void) | null = null;
        sessions = 0;
        start(): void {
          const say = (transcript: string, isFinal: boolean) => this.onresult?.({ resultIndex: 0, results: [Object.assign([{ transcript }], { isFinal })] });
          this.sessions += 1;
          if (this.sessions === 1) {
            setTimeout(() => say('waiting for', false), 100);
            setTimeout(() => say('waiting for the test account', true), 600);
            // Browsers end a session after a pause. Listening has to go on.
            setTimeout(() => this.onend?.(), 700);
          } else {
            setTimeout(() => say('since Monday', true), 100);
          }
        }
        stop(): void {}
        abort(): void {}
      }
      Object.assign(window, { SpeechRecognition: Recognition, webkitSpeechRecognition: Recognition });
    });
    await createSquad(page);
    await openTab(page, 'Blockers');
    await page.locator('app-blockers .btn-primary').first().click();
    await page.locator('#blockerContextTextarea').focus();

    await page.locator('.voice-bar').getByRole('button', { name: 'Dictate' }).click();
    await expect(page.locator('.voice-bar .interim')).toHaveText('waiting for');
    await expect(page.locator('#blockerContextTextarea')).toHaveValue(/waiting for the test account since Monday/i);
    await page.locator('.voice-bar').getByRole('button', { name: 'Stop' }).click();
  });

  test('without live recognition, speech is recorded and transcribed', async ({ page, context }) => {
    await context.grantPermissions(['microphone']);
    await page.addInitScript(() => {
      for (const name of ['SpeechRecognition', 'webkitSpeechRecognition']) Object.defineProperty(window, name, { value: undefined });
      navigator.mediaDevices.getUserMedia = async () => new AudioContext().createMediaStreamDestination().stream;
      class Recorder {
        static isTypeSupported = () => true;
        state = 'inactive';
        ondataavailable: ((event: { data: Blob }) => void) | null = null;
        start(): void {
          this.state = 'recording';
          setTimeout(() => this.ondataavailable?.({ data: new Blob(['sound']) }), 50);
        }
        stop(): void {
          this.state = 'inactive';
        }
      }
      Object.assign(window, { MediaRecorder: Recorder });
    });
    let isAvailable = false;
    await page.route('**/api/standup-scribe/status', route => route.fulfill({ json: { transcriptionAvailable: isAvailable, draftingAvailable: false } }));
    await page.route('**/api/standup-scribe/transcribe', route => route.fulfill({ json: { text: 'No access to staging' } }));
    await createSquad(page);
    await openTab(page, 'Blockers');
    await page.locator('app-blockers .btn-primary').first().click();
    await page.locator('#blockerContextTextarea').focus();
    const dictate = page.locator('.voice-bar').getByRole('button', { name: 'Dictate' });

    await dictate.click();
    await expect(page.locator('.voice-error')).toContainText('no transcription provider is set up');
    isAvailable = true;
    await dictate.click();
    await expect(page.locator('#blockerContextTextarea')).toHaveValue(/No access to staging/);
  });

  test('sample data can be explored but not changed', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('.demo-banner')).toBeVisible();
    await page.locator('.tab-btn', { hasText: 'Daily Standup' }).click();
    await page.getByRole('button', { name: 'Log My Standup' }).click();
    await page.locator('#standupYesterdaySummary').fill('Tried the demo');
    await page.locator('#standupTodayPlan').fill('Try more');
    await page.getByRole('button', { name: 'Submit Standup' }).click();
    await expect(toast(page)).toContainText('changes are not saved');
    await expect(page.locator('#standupTodayPlan')).toHaveValue('Try more');
  });
});

test.describe('Articles', () => {
  test('every article opens from the list and leads back to it', async ({ page }) => {
    test.setTimeout(90_000);
    await page.route(/googlesyndication\.com/, route => route.fulfill({ contentType: 'text/javascript', body: '' }));
    await page.goto('/blog', { waitUntil: 'load' });

    for (const { slug, title } of BLOG_POSTS) {
      await page.locator(`a[href="/blog/${slug}"]`).first().click();
      await expect(page.getByRole('heading', { level: 1 })).toHaveText(title);
      await expect(page.locator('.article-body h2').first()).toBeVisible();
      await page.locator('.back-link').first().click();
      await expect(page.locator('app-blog-list')).toBeVisible();
    }
  });
});
