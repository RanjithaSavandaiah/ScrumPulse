import { test, expect, Page } from './test';
import { Squad, createSquad, openTab, toast } from './helpers';

test.describe('Work items screen', () => {
  let squad: Squad;
  const card = (page: Page, title: string) => page.locator('app-work-item-card', { hasText: title });
  const dialog = (page: Page) => page.locator('app-add-work-item-modal');
  const guide = (page: Page) => page.locator('app-estimation-matrix-modal');
  const addItem = (data: object) => squad.api('post', '/api/workitems', { description: '', type: 'Bug', priority: 'Medium', storyPoints: 3, sprintId: squad.sprint.id, ...data });

  test.beforeEach(async ({ page }) => {
    squad = await createSquad(page);
  });

  test('every choice in the dialog ends up on the item', async ({ page }) => {
    const next = await squad.api('post', '/api/sprints', { name: 'Sprint Two', startDate: '2026-03-02', endDate: '2026-03-13', isActive: false });
    await openTab(page, 'Work Items');
    await page.getByRole('button', { name: 'Add work item' }).click();

    await dialog(page).locator('#targetSprintBoardSelect').selectOption(next.id);
    await dialog(page).locator('.type-card', { hasText: 'Bug Fix' }).click();
    await dialog(page).locator('#workItemTitleInput').fill('Login fails on Safari');
    await dialog(page).locator('#workItemAssigneeSelect').selectOption(squad.members[0].id);
    await dialog(page).locator('#workItemDescTextarea').fill('Only on iOS 17');
    await dialog(page).locator('.point-btn', { hasText: /^\s*8\s*$/ }).click();
    await dialog(page).locator('.hour-preset-btn', { hasText: '16h' }).click();
    await dialog(page).locator('.priority-chip', { hasText: 'High' }).click();
    await dialog(page).locator('.btn-save').click();

    await expect(dialog(page)).toHaveCount(0);
    await expect(toast(page)).toContainText('Work Item Added');
    await expect(card(page, 'Login fails on Safari')).toContainText('Assignee: Anna Berg');
    const [saved] = await squad.api('get', '/api/workitems');
    expect(saved).toMatchObject({ type: 'Bug', priority: 'High', storyPoints: 8, estimatedHours: 16, sprintId: next.id, description: 'Only on iOS 17' });
  });

  test('a long list opens with fifty items and shows the rest on request', async ({ page }) => {
    for (let number = 1; number <= 52; number++) await addItem({ title: `Story number ${number}` });
    await openTab(page, 'Work Items');
    const cards = page.locator('app-work-item-card');
    const more = page.getByTestId('show-more-items');

    await expect(cards).toHaveCount(50);
    await expect(more).toContainText('2 not shown');
    await more.click();

    await expect(cards).toHaveCount(52);
    await expect(more).toHaveCount(0);
  });

  test('opening the app asks for each list once', async ({ page }) => {
    const requests: string[] = [];
    page.on('request', request => {
      const { pathname, search } = new URL(request.url());
      if (request.method() === 'GET' && pathname.startsWith('/api/')) requests.push(pathname + search);
    });

    await page.goto('/app');
    await expect(page.locator('#squadSelect')).not.toHaveValue('');
    await page.waitForLoadState('networkidle');

    expect(requests).toContain('/api/workitems');
    expect(requests.filter((request, index) => requests.indexOf(request) !== index)).toEqual([]);
  });

  test('closing the dialog in either way saves nothing', async ({ page }) => {
    await openTab(page, 'Work Items');
    const close = [() => dialog(page).locator('.close-btn').click(), () => dialog(page).getByRole('button', { name: 'Cancel' }).click()];

    for (const how of close) {
      await page.locator('.empty-state').getByRole('button', { name: 'Add Story' }).click();
      await dialog(page).locator('#workItemTitleInput').fill('Never mind');
      await how();
      await expect(dialog(page)).toHaveCount(0);
    }

    expect(await squad.api('get', '/api/workitems')).toEqual([]);
  });

  test('the estimation guide fills in points and hours', async ({ page }) => {
    await openTab(page, 'Work Items');
    await page.getByRole('button', { name: 'Add work item' }).click();
    const open = () => dialog(page).getByRole('button', { name: 'Guide' }).click();
    const selectedPoints = dialog(page).locator('.point-hint-text');

    await open();
    await guide(page).getByRole('button', { name: 'Cancel' }).click();
    await expect(guide(page)).toHaveCount(0);

    await open();
    await guide(page).locator('.preset-chip', { hasText: '24h' }).click();
    await expect(guide(page).locator('.result-points')).toHaveText('5 Story Points');
    await guide(page).locator('#matrixInputHours').fill('3');
    await expect(guide(page).locator('.result-points')).toHaveText('1 Story Points');
    await guide(page).getByRole('button', { name: 'Use these values' }).click();
    await expect(guide(page)).toHaveCount(0);
    await expect(selectedPoints).toContainText('1 SP');
    await expect(dialog(page).locator('#workItemHoursInput')).toHaveValue('3');

    await open();
    await guide(page).getByRole('button', { name: /^Story Points/ }).click();
    await guide(page).locator('.point-chip-btn', { hasText: '13' }).click();
    await expect(guide(page).locator('.result-hours-badge')).toContainText('40');
    await guide(page).getByRole('button', { name: 'Use these values' }).click();
    await expect(selectedPoints).toContainText('13 SP');
    await expect(dialog(page).locator('#workItemHoursInput')).toHaveValue('48');
  });

  test('the guide can be read on its own and closed in every way', async ({ page }) => {
    await openTab(page, 'Work Items');
    const close = [
      () => guide(page).getByRole('button', { name: 'Got it' }).click(),
      () => guide(page).locator('.close-btn').click(),
      () => guide(page).locator('.modal-backdrop').click({ position: { x: 5, y: 5 } })
    ];

    for (const how of close) {
      await page.getByRole('button', { name: 'Estimation guide' }).click();
      await guide(page).getByRole('button', { name: /^Story Points/ }).click();
      await guide(page).getByRole('button', { name: /^Hours/ }).click();
      await guide(page).getByText('Overview').click();
      await expect(guide(page).locator('.result-points')).toBeVisible();
      await how();
      await expect(guide(page)).toHaveCount(0);
    }
  });

  test('sprint and assignee filters agree, whether chosen from a list or a chip', async ({ page }) => {
    const old = await squad.api('post', '/api/sprints', { name: 'Sprint Zero', startDate: '2026-02-02', endDate: '2026-02-13', isActive: false });
    await addItem({ title: 'For Anna', assigneeId: squad.members[0].id });
    await addItem({ title: 'For nobody' });
    await addItem({ title: 'Done long ago', sprintId: old.id, assigneeId: squad.members[1].id });
    await openTab(page, 'Work Items');
    const titles = page.locator('app-work-item-card .item-title');
    const chip = (bar: string, name: string) => page.locator(`${bar} button`, { hasText: name }).click();
    const everything = ['Done long ago', 'For nobody', 'For Anna'];

    await expect(titles).toHaveText(everything);
    await chip('.sprint-filter-bar', 'Sprint Zero');
    await expect(titles).toHaveText(['Done long ago']);
    await expect(page.locator('#sprintSelect')).toHaveValue(old.id);
    await chip('.sprint-filter-bar', 'All Sprints');
    await expect(titles).toHaveText(everything);
    await page.locator('#sprintSelect').selectOption(squad.sprint.id);
    await expect(titles).toHaveText(['For nobody', 'For Anna']);

    await chip('.member-filter-bar', 'Anna Berg');
    await expect(titles).toHaveText(['For Anna']);
    await chip('.member-filter-bar', 'Unassigned');
    await expect(titles).toHaveText(['For nobody']);
    await chip('.member-filter-bar', 'All Assignees');
    await page.locator('#assigneeFilter').selectOption(squad.members[1].id);
    await expect(titles).toHaveCount(0);
    await expect(page.locator('.empty-state')).toContainText('No work items found');
  });

  test('a pull request popup that is closed leaves the item where it was', async ({ page }) => {
    const item = await addItem({ title: 'Needs a pull request' });
    await squad.api('post', `/api/workitems/${item.id}/advance`, { targetStatus: 'InProgress' });
    await openTab(page, 'Work Items');
    const popup = page.getByRole('dialog', { name: 'Link the pull request' });
    const close = [
      () => popup.getByRole('button', { name: 'Cancel' }).click(),
      () => popup.getByRole('button', { name: 'Close' }).click(),
      () => popup.getByLabel('Pull request link').press('Escape')
    ];

    for (const how of close) {
      await card(page, item.title).getByRole('button', { name: 'Create PR' }).click();
      await how();
      await expect(popup).toHaveCount(0);
    }
    expect((await squad.api('get', '/api/workitems'))[0].status).toBe('InProgress');
  });

  test('the number can be typed for links that do not contain one', async ({ page }) => {
    const item = await addItem({ title: 'Reviewed in Gerrit' });
    await squad.api('post', `/api/workitems/${item.id}/advance`, { targetStatus: 'InProgress' });
    await openTab(page, 'Work Items');
    await card(page, item.title).getByRole('button', { name: 'Create PR' }).click();
    const popup = page.getByRole('dialog', { name: 'Link the pull request' });

    await popup.getByLabel('Pull request link').fill('https://git.example.com/changes/42');
    await popup.getByRole('button', { name: 'Save and continue' }).click();
    await expect(popup.getByRole('alert')).toHaveText('Enter the pull request number');
    await popup.getByLabel('Pull request number').fill('CL-42');
    await popup.getByRole('button', { name: 'Save and continue' }).click();

    await expect(popup).toHaveCount(0);
    await expect(card(page, item.title).getByRole('link', { name: 'CL-42' })).toHaveAttribute('href', 'https://git.example.com/changes/42');
    await expect(card(page, item.title).getByRole('button', { name: 'Approve PR' })).toBeVisible();
  });

  test('a finished item cannot be moved again, and nobody claims its tests passed', async ({ page }) => {
    const item = await addItem({ title: 'Almost done' });
    for (const targetStatus of ['InProgress', 'PrCreated', 'PrApproved', 'Merged', 'InQa']) {
      await squad.api('post', `/api/workitems/${item.id}/advance`, { targetStatus, prNumber: '#7', prUrl: 'https://github.com/a/b/pull/7' });
    }
    await openTab(page, 'Work Items');

    await card(page, item.title).getByRole('button', { name: 'Mark Done' }).click();

    await expect(card(page, item.title).locator('.status-badge')).toHaveText('Done');
    await expect(card(page, item.title).locator('.action-buttons button')).toHaveCount(0);
    expect((await page.request.post(`/api/workitems/${item.id}/advance`, { data: { targetStatus: 'Done' } })).status()).toBe(400);
    expect((await squad.api('get', '/api/sprints'))[0].deliveredStoryPoints).toBe(3);
    await card(page, item.title).getByRole('button', { name: 'Quality gates' }).click();
    await expect(page.locator('#gateDodUnitTests')).not.toBeChecked();
    await expect(page.locator('#gateDodStagingVerified')).not.toBeChecked();
  });

  test('Cancel in the quality gates dialog cancels', async ({ page }) => {
    const item = await addItem({ title: 'Has gates' });
    await openTab(page, 'Work Items');
    const gates = page.locator('app-quality-gates-modal');
    const open = () => card(page, item.title).getByRole('button', { name: 'Quality gates' }).click();

    await open();
    await page.locator('#gateDodUnitTests').check();
    await gates.getByRole('button', { name: 'Cancel' }).click();
    await open();
    await expect(page.locator('#gateDodUnitTests')).not.toBeChecked();

    await gates.getByRole('button', { name: 'Change the list' }).click();
    const settings = page.locator('app-configure-gates-modal .modal-content');
    await expect(settings).toBeVisible();
    await settings.getByRole('button', { name: 'Cancel' }).click();
    await expect(settings).toHaveCount(0);

    await page.locator('#gateDodUnitTests').check();
    await gates.getByRole('button', { name: 'Save Gates' }).click();
    await expect(gates).toHaveCount(0);
    await open();
    await expect(page.locator('#gateDodUnitTests')).toBeChecked();
  });
});

test.describe('Sprint dialog', () => {
  let squad: Squad;
  const dialog = (page: Page) => page.locator('app-edit-sprint-modal');
  const open = (page: Page) => page.getByRole('button', { name: 'Create Sprint' }).click();

  test.beforeEach(async ({ page }) => {
    squad = await createSquad(page);
    await openTab(page, 'Work Items');
  });

  test('points, hours and working day are converted into each other and saved', async ({ page }) => {
    await open(page);
    await page.locator('#sprintNameInput').fill('Sprint Two');
    await page.locator('#sprintStartDateInput').fill('2026-03-02');
    await page.locator('#sprintEndDateInput').fill('2026-03-13');
    await expect(dialog(page).locator('.days-val')).toHaveText('10 working days');
    await page.locator('#sprintActiveCheckbox').locator('..').click();
    await expect(dialog(page).locator('.toggle-txt')).toHaveText('Not active');

    await page.locator('#committedStoryPointsInput').fill('10');
    const converted = dialog(page).locator('.conv-value');
    for (const [preset, hours] of [['8.0h', '80'], ['8.5h', '85'], ['9.0h', '90']]) {
      await dialog(page).locator('.preset-pill', { hasText: preset }).click();
      await expect(converted).toContainText(`${hours} Team Hours`);
    }
    await page.locator('#sprintDailyHoursInput').fill('6');
    await expect(converted).toContainText('60 Team Hours');

    await dialog(page).getByRole('button', { name: 'Estimated Hours' }).click();
    await page.locator('#committedHoursInput').fill('120');
    await expect(converted).toContainText('20 Story Points');
    await dialog(page).getByRole('button', { name: 'Story Points', exact: true }).click();
    await expect(page.locator('#committedStoryPointsInput')).toHaveValue('20');

    await dialog(page).getByRole('button', { name: /Auto-Calculate/ }).click();
    await expect(dialog(page).locator('.capacity-summary-alert')).toContainText('1 developer from Team Roster across 10 working days');
    await expect(page.locator('#committedStoryPointsInput')).toHaveValue('7');

    await dialog(page).getByRole('button', { name: 'Create Sprint' }).click();
    await expect(dialog(page)).toHaveCount(0);
    const saved = (await squad.api('get', '/api/sprints')).find((sprint: { name: string }) => sprint.name === 'Sprint Two');
    expect(saved).toMatchObject({ isActive: false, committedStoryPoints: 7, dailyWorkingHours: 6 });
  });

  test('can be left in every way without creating a sprint', async ({ page }) => {
    const close = [
      () => dialog(page).getByRole('button', { name: 'Cancel' }).click(),
      () => dialog(page).locator('.close-btn').first().click(),
      () => dialog(page).locator('.modal-backdrop').click({ position: { x: 5, y: 5 } })
    ];

    for (const how of close) {
      await open(page);
      await dialog(page).getByRole('button', { name: 'Guide' }).click();
      await page.locator('app-estimation-matrix-modal').getByRole('button', { name: 'Got it' }).click();
      await dialog(page).getByText('Commitment', { exact: true }).click();
      await expect(dialog(page).locator('.modal-title')).toBeVisible();
      await how();
      await expect(dialog(page)).toHaveCount(0);
    }
    expect(await squad.api('get', '/api/sprints')).toHaveLength(1);
  });
});

test.describe('Quality gates of the squad', () => {
  test('can be reordered, relaxed, extended, removed and reset', async ({ page }) => {
    const squad = await createSquad(page);
    await openTab(page, 'Work Items');
    const settings = page.locator('app-configure-gates-modal');
    const labels = settings.locator('.criterion-label');
    const row = (index: number) => settings.locator('.criterion-row').nth(index);
    await page.locator('#btnConfigureTeamGates').click();

    for (const [tab, first, second] of [
      ['Definition of Ready (DoR)', 'Acceptance criteria are clear', 'Dependencies are known'],
      ['Definition of Done (DoD)', 'Tests pass', 'Code is reviewed']
    ]) {
      await settings.locator('.gate-tab-btn', { hasText: tab }).click();
      await row(0).getByTitle('Move down').click();
      await expect(labels.nth(0)).toHaveText(second);
      await row(1).getByTitle('Move up').click();
      await expect(labels.nth(0)).toHaveText(first);
      await row(0).getByTitle('Click to toggle required status').click();
      await expect(row(0)).toContainText('Optional');

      const count = await labels.count();
      await settings.locator('#newCriterionLabel').fill(`Extra for ${tab}`);
      await settings.locator('#newCriterionLabel').press('Enter');
      await settings.locator('#newCriterionLabel').fill('With guidance');
      await settings.locator('#newCriterionDesc').fill('Ask Anna');
      await settings.locator('.required-checkbox-label input').uncheck();
      // The app redraws once per frame, and a person never types faster than that.
      await page.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
      await settings.locator('#newCriterionDesc').press('Enter');
      await expect(labels).toHaveCount(count + 2);
      await expect(row(count + 1)).toContainText('Ask Anna');
      await expect(row(count + 1)).toContainText('Optional');
      await row(1).getByTitle('Remove criterion').click();
      await expect(labels).toHaveCount(count + 1);
    }

    await settings.getByRole('button', { name: 'Save criteria' }).click();
    await expect(settings).toHaveCount(0);
    const saved = await squad.api('get', `/api/teams/${squad.id}/quality-gates`);
    expect(saved.dorCriteria.map((criterion: { label: string }) => criterion.label)).toContain('Extra for Definition of Ready (DoR)');
    expect(saved.dodCriteria[0]).toMatchObject({ label: 'Tests pass', isRequired: false });

    await page.locator('#btnConfigureTeamGates').click();
    await settings.locator('.gate-tab-btn', { hasText: 'DoD' }).click();
    await settings.locator('.gate-tab-btn', { hasText: 'DoR' }).click();
    await settings.getByRole('button', { name: 'Reset to Defaults' }).click();
    await expect(labels).toHaveCount(4);
    await settings.locator('.close-btn').click();
    await expect(settings).toHaveCount(0);
  });
});
