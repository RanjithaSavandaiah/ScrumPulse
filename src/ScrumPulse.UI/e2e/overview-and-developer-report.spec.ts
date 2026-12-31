import { readFile } from 'node:fs/promises';
import { test, expect } from './test';
import { createSquad, openTab, Squad } from './helpers';

const daysFromNow = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();

/** A story is not accepted without criteria. */
const STORY = '**Acceptance Criteria (DoR):**\nIt works.';

/** Anna finished a story and a task of it in a sprint that has ended, and works on something now. */
async function withHistory(squad: Squad): Promise<void> {
  const [anna, bob] = squad.members;
  const ended = await squad.api('post', '/api/sprints', { name: 'Sprint Zero', goal: '', startDate: daysFromNow(-22), endDate: daysFromNow(-9), isActive: false, committedStoryPoints: 10 });
  const add = (title: string, sprintId: string, more = {}) =>
    squad.api('post', '/api/workitems', { title, description: STORY, type: 'UserStory', priority: 'High', storyPoints: 2, assigneeId: anna.id, sprintId, ...more });
  const finish = (item: { id: string }) =>
    squad.api('post', `/api/workitems/${item.id}/advance`, { targetStatus: 'Done', customTimestampUtc: daysFromNow(-12) });

  const story = await add('Pay by invoice', ended.id);
  await finish(await add('Build the form', ended.id, { type: 'TaskPbi', parentKey: story.key, estimatedHours: 6, storyPoints: 0 }));
  await finish(await add('Show the total', ended.id, { storyPoints: 1 }));

  const current = await add('Export invoices', squad.sprint.id);
  await squad.api('post', `/api/workitems/${current.id}/advance`, { targetStatus: 'InProgress' });
  await add('Archive invoices', squad.sprint.id, { assigneeId: bob.id, type: 'Bug' });
  await squad.api('post', '/api/blockers', { title: 'No access to the bank', description: 'Asked twice', category: 'EnvironmentAccess', slaHoursLimit: 8, blockedHours: 0, workItemId: current.id, raisedById: anna.id, sprintId: squad.sprint.id });
}

test.describe('Overview', () => {
  test('shows where the work is, who has it and when it arrives', async ({ page }) => {
    await withHistory(await createSquad(page));
    await openTab(page, 'Overview', 'developer');
    const overview = page.locator('app-overview');

    await expect(overview.getByRole('heading', { level: 2 })).toHaveText('Welcome back');
    await expect(overview.locator('app-sprint-pulse')).toContainText('0 of 20 points done');
    await expect(overview.locator('.circle')).toHaveCount(2);
    await expect(overview.locator('.attention')).toContainText('No access to the bank');

    await overview.getByRole('button', { name: '1 item in building, some are blocked' }).click();
    await overview.locator('.bubble').click();
    await expect(overview.locator('.popup')).toContainText(/Export invoices.*Anna Berg/s);
    await expect(overview.locator('app-work-item-details .blocker')).toContainText('No access to the bank');
    await overview.getByRole('button', { name: 'Close' }).click();
    await expect(overview.locator('app-work-item-details')).toHaveCount(0);
    await overview.locator('.directions li button', { hasText: 'Export invoices' }).click();
    await expect(overview.locator('.popup')).toBeVisible();
    await overview.locator('.bubble.selected').click();
    await expect(overview.locator('.popup')).toHaveCount(0);
    await overview.locator('.circle.open').click();
    await expect(overview.locator('.bubble')).toHaveCount(0);

    await overview.getByRole('button', { name: /^On foot/ }).click();
    await expect(overview.locator('.card')).toContainText('On foot, at half the pace');
    await overview.getByRole('button', { name: 'Satellite' }).click();
    await expect(overview.locator('img.city')).toHaveJSProperty('naturalWidth', 1600);
    await overview.getByRole('button', { name: 'Map', exact: true }).click();

    await overview.getByLabel('Whose work').selectOption({ label: 'Bob Lund' });
    await expect(overview.locator('.circle')).toHaveCount(1);
    await overview.getByLabel('Whose work').selectOption('');

    await overview.getByRole('button', { name: 'List' }).click();
    await expect(overview.locator('.item-list li')).toHaveCount(2);
    await overview.getByLabel('Search').fill('archive');
    await overview.locator('.item-list button').click();
    await expect(overview.locator('app-work-item-details')).toContainText('Bob Lund');
    await overview.getByRole('button', { name: 'Close' }).click();

    await overview.getByRole('button', { name: 'Route' }).click();
    await expect(overview.locator('.circle')).toHaveCount(1);
  });

  test('keeps a full backlog in one circle and lets the items out', async ({ page }) => {
    const squad = await createSquad(page);
    for (let number = 1; number <= 7; number++) {
      await squad.api('post', '/api/workitems', { title: `Item ${number}`, description: STORY, type: 'UserStory', priority: 'Low', storyPoints: 1, sprintId: squad.sprint.id });
    }
    await openTab(page, 'Overview', 'developer');
    const bubbles = page.locator('.bubble');
    const circle = page.getByRole('button', { name: '7 items in planned' });

    await circle.click();
    await expect(bubbles).toHaveCount(7);
    await bubbles.first().click();
    await expect(page.locator('.popup')).toContainText('Item');
    await page.locator('.dimmed').click({ position: { x: 5, y: 300 } });
    await expect(bubbles).toHaveCount(0);

    await circle.click();
    await circle.click();
    await expect(bubbles).toHaveCount(0);

    await page.locator('.directions summary', { hasText: 'Planned' }).click();
    await page.getByRole('button', { name: 'Show 2 more' }).click();
    await expect(page.locator('.directions details[open] li')).toHaveCount(7);
  });

  test('links to the other tabs, also twice', async ({ page }) => {
    await createSquad(page);
    await openTab(page, 'Overview', 'developer');

    for (let round = 0; round < 2; round++) {
      await page.locator('.figure', { hasText: 'Pull requests' }).click();
      await expect(page.locator('app-pr-metrics')).toBeVisible();
      await page.locator('.tab-btn', { hasText: 'Overview' }).click();
      await expect(page.locator('app-overview')).toBeVisible();
    }

    await page.locator('.tab-btn', { hasText: 'Kudos' }).click();
    await page.reload();
    await expect(page.locator('app-kudos')).toBeVisible();
  });

  test('offers to load the patterns again after a failure', async ({ page }) => {
    await createSquad(page);
    await page.route('**/api/overview', route => route.fulfill({ status: 500, body: '{}' }));
    await openTab(page, 'Overview', 'developer');
    await expect(page.locator('app-overview [role=alert]')).toContainText('could not be loaded');

    await page.unroute('**/api/overview');
    await page.locator('app-overview').getByRole('button', { name: 'Try again' }).click();

    await expect(page.locator('app-sprint-patterns')).toBeVisible();
  });
});

test.describe('Developer report', () => {
  test('counts what was finished and can be saved', async ({ page }) => {
    await withHistory(await createSquad(page));
    await openTab(page, 'Developer Report');
    const report = page.frameLocator('iframe[title="Developer report"]');

    await expect(report.getByRole('heading', { level: 1 })).toHaveText('Developer output: Sprint Zero to Sprint One');
    await expect(report.locator('section', { hasText: 'Overall order' }).locator('tbody tr')).toContainText(['Anna Berg']);
    await expect(report.locator('section', { hasText: 'Overall order' }).locator('.measure').first()).toContainText('2 1st');
    await expect(report.locator('body')).not.toContainText('Bob Lund');

    await report.locator('summary', { hasText: 'Anna Berg' }).click();
    await expect(report.locator('.items')).toContainText('Build the form');
    await expect(report.locator('.items')).not.toContainText('Pay by invoice');

    await page.getByLabel('To', { exact: true }).selectOption({ label: 'Sprint Zero' });
    await expect(report.getByRole('heading', { level: 1 })).toHaveText('Developer output: Sprint Zero');

    const save = async (button: string) => {
      const [file] = await Promise.all([page.waitForEvent('download'), page.getByRole('button', { name: button }).click()]);
      return { name: file.suggestedFilename(), content: await readFile(await file.path()) };
    };
    const saved = await save('Save report');
    expect(saved.name).toMatch(/^Developer-report_Sprint-Zero_.*\.html$/);
    expect(saved.content.toString()).toContain('Anna Berg');
    expect((await save('Excel')).name).toMatch(/\.xlsx$/);

    await page.getByLabel('For', { exact: true }).selectOption('management');
    await expect(report.getByRole('heading', { level: 1 })).toHaveText('Squad results: Sprint Zero');
    await expect(report.locator('body')).not.toContainText('Anna Berg');
    expect((await save('Save report')).name).toMatch(/^Squad-results_/);

    await page.locator('iframe').evaluate((frame: HTMLIFrameElement) => { frame.contentWindow!.print = () => { document.title = 'printed'; }; });
    await page.getByRole('button', { name: 'Print' }).click();
    await expect(page).toHaveTitle('printed');
  });

  test('is closed to everybody but a Scrum Master', async ({ page }) => {
    const squad = await createSquad(page);
    await page.context().clearCookies();
    await page.request.post('/api/auth/join', { data: { joinCode: squad.joinCode, displayName: 'Anna' } });

    expect((await page.request.get('/api/developer-report')).status()).toBe(403);
    await page.goto('/app#developer-report');
    await expect(page.locator('main')).toContainText('Only a Scrum Master can open this report.');
    await expect(page.locator('.tab-btn', { hasText: 'Developer Report' })).toHaveCount(0);
  });

  test('can be loaded again after a failure', async ({ page }) => {
    await createSquad(page);
    await page.route('**/api/developer-report*', route => route.fulfill({ status: 500, body: '{}' }));
    await openTab(page, 'Developer Report');
    await expect(page.locator('app-developer-report [role=alert]')).toBeVisible();

    await page.unroute('**/api/developer-report*');
    await page.locator('app-developer-report').getByRole('button', { name: 'Try again' }).click();

    await expect(page.locator('iframe[title="Developer report"]')).toBeVisible();
  });
});

test('A squad that delivered little does not get a good grade', async ({ page }) => {
  await withHistory(await createSquad(page));
  await openTab(page, 'Team Performance', 'developer');

  // One of ten committed points was delivered in the sprint that has ended.
  await expect(page.locator('.grade-letter')).toHaveText('D');
  await expect(page.locator('.grade-parts li').first()).toContainText('10% of the committed points were delivered');
  await expect(page.locator('.grade-limit')).toContainText('Less than a quarter');
  await expect(page.locator('.hero-meta')).toContainText('1 sprints analyzed');

  await page.locator('.hero-grade-card .btn-refresh').click();
  await expect(page.locator('.grade-letter')).toHaveText('D');
});

test('A squad without a finished sprint gets no grade yet', async ({ page }) => {
  await createSquad(page);
  await openTab(page, 'Team Performance', 'developer');

  await expect(page.locator('.no-data-card')).toContainText('Sprint One is still running');
  await page.locator('.no-data-card').getByRole('button', { name: 'Refresh' }).click();
  await expect(page.locator('.no-data-card')).toBeVisible();
});

test('A task can be made part of a story', async ({ page }) => {
  const squad = await createSquad(page);
  const story = await squad.api('post', '/api/workitems', { title: 'Pay by invoice', description: STORY, type: 'UserStory', priority: 'High', storyPoints: 3, sprintId: squad.sprint.id });
  const task = await squad.api('post', '/api/workitems', { title: 'Build the form', description: '', type: 'TaskPbi', priority: 'High', storyPoints: 1, sprintId: squad.sprint.id });
  await openTab(page, 'Work Items');

  await page.locator('.work-item-card', { hasText: task.key }).locator('.btn-edit').click();
  await page.getByLabel('Part of').selectOption(story.key);
  await page.locator('app-add-work-item-modal').getByRole('button', { name: 'Save Changes' }).click();
  await expect(page.locator('app-add-work-item-modal')).toHaveCount(0);

  const saved = (await squad.api('get', '/api/workitems')).find((item: { id: string }) => item.id === task.id);
  expect(saved.parentKey).toBe(story.key);
});
