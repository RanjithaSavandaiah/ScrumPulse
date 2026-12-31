import { test, expect, Page } from './test';
import { Squad, createSquad, openTab, toast } from './helpers';

/** Every dialog closes with × and Cancel. Neither may send anything. */
async function closesWithoutSaving(page: Page, dialog: string, open: () => Promise<void>, touch: () => Promise<void>): Promise<void> {
  const sent: string[] = [];
  page.on('request', request => {
    if (request.method() !== 'GET') sent.push(`${request.method()} ${request.url()}`);
  });

  for (const button of ['.close-btn', '.btn-secondary:text-is("Cancel")']) {
    await open();
    await touch();
    await page.locator(dialog).locator(button).click();
    await expect(page.locator(dialog)).toHaveCount(0);
  }
  expect(sent).toEqual([]);
}

const at = (page: Page, dialog: string, className: string, text: string | RegExp) => page.locator(dialog).locator(className, { hasText: text }).first();

test.describe('Dialogs of the daily work', () => {
  let squad: Squad;

  test.beforeEach(async ({ page }) => {
    squad = await createSquad(page);
  });

  test('blocker: source, suggestion and SLA are saved, and resolving uses a preset', async ({ page }) => {
    const dialog = 'app-add-blocker-modal';
    await openTab(page, 'Blockers');
    const open = () => page.getByRole('button', { name: /Raise|Log|Report|Add/ }).and(page.locator('app-blockers .btn-primary, app-blockers .btn-danger')).first().click();
    await closesWithoutSaving(page, dialog, open, () => page.locator('#blockerSummaryInput').fill('Nothing'));

    await open();
    await at(page, dialog, '.category-card', 'Third-Party Dependency').click();
    await at(page, dialog, '.preset-chip', 'payment gateway').click();
    await at(page, dialog, '.sla-chip', '24 Hours').click();
    await page.locator('#blockedHoursInput').fill('6');
    await page.locator(dialog).locator('.btn-save').click();
    await expect(page.locator(dialog)).toHaveCount(0);

    const [saved] = await squad.api('get', '/api/blockers');
    expect(saved).toMatchObject({ category: 'ThirdPartyApi', slaHoursLimit: 24, blockedHours: 6, title: 'Third-party payment gateway mock response needed' });

    const resolve = 'app-resolve-blocker-modal';
    const openResolve = () => page.locator('app-blocker-card').getByRole('button', { name: /Resolve/ }).click();
    await closesWithoutSaving(page, resolve, openResolve, () => at(page, resolve, '.preset-btn', 'Environment works').click());
    await openResolve();
    await at(page, resolve, '.preset-btn', 'Access was granted').click();
    await page.locator('#resolveBlockedHoursInput').fill('7');
    await page.locator(resolve).locator('.btn-confirm').click();
    await expect(page.locator(resolve)).toHaveCount(0);
    expect((await squad.api('get', '/api/blockers'))[0]).toMatchObject({ isResolved: true, resolutionNotes: 'Access was granted', blockedHours: 7 });
  });

  test('leave: every length preset, half days, person, category and reason', async ({ page }) => {
    const dialog = 'app-book-leave-modal';
    await openTab(page, 'Leave & Capacity');
    const open = () => page.getByRole('button', { name: 'Book leave' }).click();
    await closesWithoutSaving(page, dialog, open, () => page.locator('#leaveReasonInput').fill('Nothing'));

    await open();
    await at(page, dialog, '.member-chip', 'Bob Lund').click();
    await expect(page.locator('#leaveMemberSelect')).toHaveValue(squad.members[1].id);
    await page.locator('#leaveStartDateInput').fill('2027-03-01');
    const impact = page.locator(dialog).locator('.capacity-impact-preview');
    for (const [preset, end, days] of [['1 Full Day', '2027-03-01', 1], ['2 Days', '2027-03-02', 2], ['3 Days', '2027-03-03', 3], ['1 Week', '2027-03-05', 5], ['½ Day (1st Half)', '2027-03-01', 0.5], ['½ Day (2nd Half)', '2027-03-01', 0.5]] as const) {
      await at(page, dialog, '.duration-chip', preset).click();
      await expect(page.locator('#leaveEndDateInput')).toHaveValue(end);
      await expect(impact).toContainText(`${days} day(s)`);
    }
    await at(page, dialog, '.slot-card', 'First Half').click();
    await at(page, dialog, '.type-card', 'Sick Leave').click();
    await at(page, dialog, '.preset-chip', 'Medical Checkup').click();
    await page.locator(dialog).locator('.btn-save').click();
    await expect(page.locator(dialog)).toHaveCount(0);

    const [saved] = await squad.api('get', '/api/leaves');
    expect(saved).toMatchObject({ teamMemberId: squad.members[1].id, leaveSlot: 'FirstHalf', leaveType: 'Sick Leave', totalDays: 0.5, reason: 'Medical Checkup / Sick Leave' });
  });

  test('leave schedule can be narrowed by period, own dates and person', async ({ page }) => {
    const [anna, bob] = squad.members;
    const year = new Date().getFullYear();
    const leave = (teamMemberId: string, date: string, reason: string) => squad.api('post', '/api/leaves', { teamMemberId, startDate: date, endDate: date, reason });
    await leave(anna.id, `${year}-01-14`, 'This year');
    await leave(bob.id, `${year - 1}-06-10`, 'Last year');
    await openTab(page, 'Leave & Capacity');
    const reasons = page.locator('app-capacity .cell-reason');
    const [period, person] = [page.locator('.schedule-select').first(), page.locator('.schedule-select').last()];

    await expect(reasons).toHaveCount(2);
    await period.selectOption(`YEAR_${year}`);
    await expect(reasons).toHaveCount(1);
    await period.selectOption('ALL');
    await person.selectOption(bob.id);
    await expect(reasons).toContainText(['Last year']);
    await person.selectOption('ALL');

    await period.selectOption('CUSTOM');
    const [from, to] = [page.locator('.schedule-date-input').first(), page.locator('.schedule-date-input').last()];
    await expect(from).not.toHaveValue('');
    await from.fill(`${year - 1}-06-01`);
    await to.fill(`${year - 1}-06-30`);
    await expect(reasons).toContainText(['Last year']);
    await page.getByTitle('Reset custom dates').click();
    await expect(from).toHaveValue('');
    await expect(reasons).toHaveCount(2);
  });

  test('standup: person, energy and suggestions are saved, then edited and deleted from the dialog', async ({ page }) => {
    const dialog = 'app-log-standup-modal';
    await openTab(page, 'Daily Standup');
    const open = () => page.getByRole('button', { name: 'Log My Standup' }).click();
    await closesWithoutSaving(page, dialog, open, () => page.locator('#standupTodayPlan').fill('Nothing'));

    await open();
    await at(page, dialog, '.member-chip', 'Bob Lund').click();
    await at(page, dialog, '.energy-card', 'Fatigued').click();
    await at(page, dialog, '.preset-chip', 'Fixed a bug').click();
    await at(page, dialog, '.preset-chip', 'Reviewed a pull request').click();
    await expect(page.locator('#standupYesterdaySummary')).toHaveValue('Fixed a bug; Reviewed a pull request');
    await at(page, dialog, '.preset-chip', 'Refine stories').click();
    await at(page, dialog, '.blocker-chip', 'approve the API').click();
    await page.locator(dialog).locator('.btn-save').click();
    await expect(page.locator(dialog)).toHaveCount(0);

    const entry = page.locator('.standup-item', { hasText: 'Bob Lund' });
    await expect(entry).toContainText('Energy: 2/5');
    await expect(entry.locator('.blocker-line')).toContainText('Waiting for the client to approve the API');

    await entry.getByTitle('Edit this standup update').click();
    await page.locator(dialog).getByRole('button', { name: 'Delete Update' }).click();
    await expect(page.locator(dialog)).toHaveCount(0);
    await expect(entry).toHaveCount(0);
    await expect(toast(page)).toContainText(['Standup Logged', 'Standup Deleted']);
  });

  test('standup feed is filtered and paged', async ({ page }) => {
    const [anna, bob] = squad.members;
    const old = await squad.api('post', '/api/sprints', { name: 'Sprint Zero', startDate: '2026-02-02', endDate: '2026-02-13', isActive: false });
    const log = (member: { id: string }, plan: string, sprintId = squad.sprint.id) =>
      squad.api('post', '/api/standups', { teamMemberId: member.id, yesterdaySummary: 'Worked', todayPlan: plan, blockersText: 'None', moodScore: 4, sprintId });
    for (let day = 1; day <= 6; day++) await log(anna, `Plan ${day}`);
    await log(bob, 'Test plan', old.id);
    await openTab(page, 'Daily Standup');
    const entries = page.locator('.standup-item');
    const pageInfo = page.locator('.page-number-current');

    await page.locator('#standupPageSize').selectOption('5');
    await expect(entries).toHaveCount(5);
    await page.getByRole('button', { name: /Next »/ }).click();
    await expect(pageInfo).toContainText('Page 2 of 2');
    await expect(entries).toHaveCount(2);
    await page.getByRole('button', { name: /Prev/ }).click();
    await expect(pageInfo).toContainText('Page 1 of 2');
    await page.locator('#standupPageSize').selectOption('10');
    await expect(entries).toHaveCount(7);

    await page.locator('#standupSprintFilter').selectOption(old.id);
    await expect(entries).toHaveCount(1);
    await page.locator('#standupEngineerFilter').selectOption(anna.id);
    await expect(entries).toHaveCount(0);
    await page.locator('#standupSprintFilter').selectOption('ALL');
    await expect(entries).toHaveCount(6);
  });

  test('retro: a card in every column can be edited, voted for and deleted', async ({ page }) => {
    const dialog = 'app-add-retro-card-modal';
    await openTab(page, 'Retrospective');
    const open = () => page.getByRole('button', { name: 'Add Retro Card' }).click();
    await closesWithoutSaving(page, dialog, open, () => page.locator('#retroContentTextarea').fill('Nothing'));

    for (const [index, [category, preset]] of [['Went Well', 'Pairing in the morning'], ["Didn't Go Well", 'Staging was down'], ['Ideas', 'Automate the regression tests']].entries()) {
      const column = page.locator('.column-panel').nth(index);
      await open();
      await at(page, dialog, '.category-card', category).click();
      await page.locator('#retroAuthorSelect').selectOption(squad.members[0].id);
      await at(page, dialog, '.preset-chip', preset).click();
      await page.locator(dialog).locator('.btn-save').click();
      const card = column.locator('.retro-card', { hasText: preset });
      await expect(card).toContainText('Anna Berg');

      await expect(card.locator('.btn-vote')).toHaveText(/^\s*1\s*$/);
      await card.locator('.btn-vote').click();
      await expect(card.locator('.btn-vote')).toHaveText(/^\s*2\s*$/);

      await card.getByTitle('Edit Note').click();
      await page.locator('#retroContentTextarea').fill(`Edited ${category}`);
      await page.locator(dialog).locator('.btn-save').click();
      const edited = column.locator('.retro-card', { hasText: `Edited ${category}` });
      await expect(edited).toBeVisible();

      await edited.getByTitle('Delete Note').click();
      await page.locator('app-confirm-modal').getByRole('button', { name: 'Cancel' }).click();
      await expect(edited).toBeVisible();
      await edited.getByTitle('Delete Note').click();
      await page.locator('app-confirm-modal').getByRole('button', { name: 'Delete Note' }).click();
      await expect(edited).toHaveCount(0);
    }
  });

  test('retro: action items are created, completed, edited and kept per sprint', async ({ page }) => {
    const old = await squad.api('post', '/api/sprints', { name: 'Sprint Zero', startDate: '2026-02-02', endDate: '2026-02-13', isActive: false });
    await openTab(page, 'Retrospective');
    const dialog = page.locator('app-retro .modal-content');
    const open = () => page.getByTitle('Add Action Item').click();
    for (const close of [
      () => dialog.locator('.close-btn').click(),
      () => dialog.getByRole('button', { name: 'Cancel' }).click(),
      () => page.locator('app-retro .modal-backdrop').click({ position: { x: 5, y: 5 } })
    ]) {
      await open();
      await dialog.locator('.modal-title').click();
      await close();
      await expect(dialog).toHaveCount(0);
    }

    await open();
    await page.locator('#retroActionTitleInput').fill('Limit work in progress');
    await page.locator('#retroActionAssigneeSelect').selectOption(squad.members[1].id);
    await page.locator('#retroActionDueDateInput').fill('2027-01-15');
    await dialog.locator('.btn-save').click();
    const action = page.locator('.action-item-card', { hasText: 'Limit work in progress' });
    await expect(action).toContainText('Bob Lund');

    await action.getByTitle('Edit Action Item').click();
    await page.locator('#retroActionCompletedCheckbox').check();
    await dialog.locator('.btn-save').click();
    await expect(dialog).toHaveCount(0);
    await expect(action.getByRole('checkbox')).toBeChecked();
    expect((await squad.api('get', '/api/retrospectives/actions'))[0]).toMatchObject({ isCompleted: true, assigneeId: squad.members[1].id });

    await page.locator('app-retro #sprintSelect').selectOption(old.id);
    await expect(action).toHaveCount(0);
    await page.locator('app-retro .sprint-chip', { hasText: 'All Sprints' }).click();
    await expect(action).toBeVisible();
    await page.locator('app-retro .sprint-chip', { hasText: 'Sprint Zero' }).click();
    await expect(action).toHaveCount(0);
    await page.locator('app-retro .sprint-chip', { hasText: 'Sprint One' }).click();

    await action.getByTitle('Delete Action Item').click();
    await page.locator('app-confirm-modal').getByRole('button', { name: 'Cancel' }).click();
    await action.getByTitle('Delete Action Item').click();
    await page.locator('app-confirm-modal').getByRole('button', { name: 'Delete Action Item' }).click();
    await expect(action).toHaveCount(0);
  });

  test('kudos: badge, person and message by one click, and all three reactions', async ({ page }) => {
    const dialog = 'app-give-kudos-modal';
    await openTab(page, 'Kudos');
    const open = () => page.getByRole('button', { name: 'Give Kudos' }).click();
    await closesWithoutSaving(page, dialog, open, () => page.locator('#kudosMessageTextarea').fill('Nothing'));

    await open();
    await page.locator('#kudosSenderSelect').selectOption(squad.members[1].id);
    await at(page, dialog, '.member-chip', 'Anna Berg').click();
    await at(page, dialog, '.badge-card', 'Client Shoutout').click();
    await at(page, dialog, '.preset-chip', 'liked your demo').click();
    await page.locator(dialog).locator('.btn-save').click();

    const card = page.locator('.kudos-card');
    await expect(card).toContainText('The client liked your demo.');
    await expect(card.locator('.kudos-author')).toContainText(/Bob Lund.*Anna Berg/s);
    await expect(card.locator('.kudos-badge')).toContainText('Client Shoutout');
    for (const reaction of [/Applaud/, /Zap/, /Heart/]) {
      const button = card.getByTitle(reaction);
      await button.click();
      await expect(button.locator('.reaction-count')).toHaveText('1');
    }
    await page.reload({ waitUntil: 'domcontentloaded' });
    await page.locator('.tab-btn', { hasText: 'Kudos' }).click();
    await expect(card.locator('.reaction-count')).toHaveText(['1', '1', '1']);
  });

  test('1:1 review: ratings, suggestions and agreements are what the employee reads later', async ({ page, browser, baseURL }) => {
    const dialog = 'app-record-feedback-modal';
    await openTab(page, 'Monthly 1:1');
    const open = () => page.locator('#btnOpenRecordFeedback').click();
    await closesWithoutSaving(page, dialog, open, () => page.locator('#feedbackSmTextarea').fill('Nothing'));

    await open();
    await page.locator('#reviewMemberSelect').selectOption(squad.members[0].id);
    await page.locator('#reviewMonthPickerInput').fill('2026-11');
    await page.locator(dialog).locator('.dial-btn').nth(2).click();
    await page.locator(dialog).locator('.star-btn').nth(3).click();
    for (const preset of ['Quick with reviews', 'Good tech talks', 'Client trusts', 'I improved the tests']) await at(page, dialog, '.preset-chip', preset).click();
    await page.locator('#feedbackActionsTextarea').fill('Pair with Bob twice a week');
    await page.locator(dialog).locator('.btn-save').click();
    await expect(page.locator(dialog)).toHaveCount(0);
    const card = page.locator('app-reviews .feedback-card');
    await expect(card).toContainText('SM Rating: 4/5');
    await expect(card).toContainText('Happiness Index: 3/5');

    await card.getByTitle('Edit 1:1 Review').click();
    await expect(page.locator('#feedbackActionsTextarea')).toHaveValue('Pair with Bob twice a week');
    await expect(page.locator('#feedbackGoalsTextarea')).toHaveValue('');
    await page.locator('#feedbackGoalsTextarea').fill('Lead one demo');
    await page.locator(dialog).locator('.btn-save').click();
    await expect(page.locator(dialog)).toHaveCount(0);

    const { code } = await squad.api('post', `/api/teammembers/${squad.members[0].id}/sign-in-code`, {});
    const anna = await browser.newContext({ baseURL });
    try {
      const own = await anna.newPage();
      await own.request.post('/api/auth/join', { data: { joinCode: squad.joinCode, displayName: 'Anna' } });
      await openTab(own, 'My 1:1 Reviews', 'developer');
      await own.locator('#memberSignInCode').fill(code);
      await own.locator('#memberSignInCode').press('Enter');
      const mine = own.locator('app-my-reviews .feedback-card');
      await expect(mine).toContainText('Pair with Bob twice a week');
      await expect(mine).toContainText('Lead one demo');
    } finally {
      await anna.close();
    }

    await card.getByTitle('Edit 1:1 Review').click();
    await page.locator(dialog).getByRole('button', { name: 'Delete Review' }).click();
    await expect(card).toHaveCount(0);
  });
});

test.describe('When saving fails', () => {
  test('a mandatory field is marked, turns red when it is left empty, and stops being red once it is filled', async ({ page }) => {
    await createSquad(page);
    await openTab(page, 'Blockers');
    await page.locator('app-blockers .btn-primary').first().click();
    const field = page.locator('#blockerSummaryInput');
    const border = () => field.evaluate(input => getComputedStyle(input).borderColor);
    const untouched = await border();
    expect(await page.locator('label[for=blockerSummaryInput]').evaluate(label => getComputedStyle(label, '::after').content)).toContain('*');

    await field.focus();
    await field.blur();
    await expect.poll(border).not.toBe(untouched);
    const red = await border();

    await field.fill('No access to the test server');
    await field.blur();
    await expect.poll(border).not.toBe(red);
  });

  test('every dialog stays open with what was typed, says why, and works the second time', async ({ page }) => {
    test.setTimeout(90_000);
    const squad = await createSquad(page);
    await squad.api('post', '/api/blockers', { title: 'No VPN', description: 'Waiting', category: 'EnvironmentAccess', slaHoursLimit: 4, sprintId: squad.sprint.id });
    await openTab(page, 'Daily Standup');

    const cases: { tab: string; open: string; api: string; field: string; fill?: [string, string][]; save: string }[] = [
      { tab: 'Daily Standup', open: 'Log My Standup', api: '/api/standups', field: '#standupTodayPlan', fill: [['#standupYesterdaySummary', 'Reviewed code']], save: 'Submit Standup' },
      { tab: 'Work Items', open: 'Add work item', api: '/api/workitems', field: '#workItemTitleInput', fill: [['#workItemDoRTextarea', 'It works']], save: 'Add work item' },
      { tab: 'Work Items', open: 'Create Sprint', api: '/api/sprints', field: '#sprintNameInput', save: 'Create Sprint' },
      { tab: 'Pull Requests', open: 'Log pull request', api: '/api/pullrequests', field: '#prTitleInput', fill: [['#prNumberInput', '#9']], save: 'Save pull request' },
      { tab: 'Blockers', open: 'Resolve', api: '/resolve', field: '#resolutionNotesTextarea', save: 'Mark as resolved' },
      { tab: 'Leave & Capacity', open: 'Book leave', api: '/api/leaves', field: '#leaveReasonInput', save: 'Save leave' },
      { tab: 'Team Roster', open: 'Add Team Member', api: '/api/teammembers', field: '#newMemberNameInput', save: 'Save member' },
      { tab: 'Monthly 1:1', open: 'Record 1:1 Feedback', api: '/api/feedback', field: '#feedbackSmTextarea', save: 'Save review' },
      { tab: 'Retrospective', open: 'Add Retro Card', api: '/api/retrospectives/cards', field: '#retroContentTextarea', save: 'Add note' },
      { tab: 'Retrospective', open: 'Add Action', api: '/api/retrospectives/actions', field: '#retroActionTitleInput', save: 'Add action item' },
      { tab: 'Kudos', open: 'Give Kudos', api: '/api/kudos', field: '#kudosMessageTextarea', save: 'Give kudos' },
      { tab: 'Tech Debt', open: 'Log Tech Debt', api: 'debt', field: '#techDebtTitleInput', fill: [['#techDebtDescriptionTextarea', 'Old library']], save: 'Log Tech Debt' },
      { tab: 'Tech Debt', open: 'Log Tech Talk', api: 'talks', field: '#techTalkTopicInput', save: 'Log Tech Talk' }
    ];

    for (const { tab, open, api, field, fill = [], save } of cases) {
      await test.step(`${tab}: ${open}`, async () => {
        const typed = `Do not lose this, ${open}`;
        const fails = (url: URL) => url.pathname.includes(api);
        await page.locator('.tab-btn', { hasText: tab }).click();
        await page.locator('.app-main-content').getByRole('button', { name: open }).first().click();
        for (const [selector, value] of fill) await page.locator(selector).fill(value);
        await page.locator(field).fill(typed);
        const button = page.locator('.modal-backdrop').getByRole('button', { name: save });

        await page.route(fails, route => (route.request().method() === 'POST' ? route.fulfill({ status: 503, json: { detail: 'The database is restarting' } }) : route.fallback()));
        await button.click();
        await expect(toast(page).last()).toContainText('The database is restarting');
        await expect(page.locator(field)).toHaveValue(typed);
        await toast(page).last().getByRole('button', { name: 'Dismiss' }).click();
        await page.unroute(fails);

        await button.click();
        await expect(page.locator('.modal-backdrop')).toHaveCount(0);
      });
    }
  });
});
