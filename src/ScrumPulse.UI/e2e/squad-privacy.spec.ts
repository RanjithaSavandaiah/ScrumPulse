import { test, expect, APIRequestContext } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';
import { unlockScrumMaster } from './helpers';

test.describe('What one squad can see of another', () => {
  let lead: APIRequestContext;
  let outsider: APIRequestContext;
  let memberId: string;

  test.beforeEach(async ({ playwright, baseURL }) => {
    lead = await playwright.request.newContext({ baseURL });
    await lead.post('/api/auth/join', { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Lead' } });
    await expect(async () => {
      expect((await lead.post('/api/auth/verify-pin', { data: { pin: '1234' } })).ok()).toBeTruthy();
    }).toPass({ timeout: 10000 });
    memberId = (await (await lead.get('/api/teammembers')).json())[0].id;

    const otherSquad = await (await lead.post('/api/teams', { data: { name: `Neighbours ${Date.now()}` } })).json();
    outsider = await playwright.request.newContext({ baseURL });
    await outsider.post('/api/auth/join', { data: { joinCode: otherSquad.joinCode, displayName: 'Outsider' } });
  });

  test.afterEach(async () => {
    await lead.dispose();
    await outsider.dispose();
  });

  test('sick leave and its reason stay inside the squad', async () => {
    const reason = `Hospital ${Date.now()}`;
    const saved = await (await lead.post('/api/leaves', {
      data: { teamMemberId: memberId, startDate: '2026-03-02', endDate: '2026-03-03', reason, leaveType: 'Sick Leave' }
    })).json();

    try {
      expect(await (await lead.get(`/api/leaves?check=${Date.now()}`)).text()).toContain(reason);
      expect(await (await outsider.get('/api/leaves')).json()).toEqual([]);
      expect(await (await outsider.get(`/api/leaves?memberId=${memberId}`)).json()).toEqual([]);
    } finally {
      await lead.delete(`/api/leaves/${saved.id}`);
    }
  });

  test('work items, standups and exports of another squad are empty', async () => {
    for (const path of ['/api/workitems', '/api/standups', '/api/blockers', '/api/sprints', '/api/kudos']) {
      expect(await (await outsider.get(path)).json(), path).toEqual([]);
    }

    const sprintId = (await (await lead.get('/api/sprints')).json())[0].id;
    expect((await outsider.get(`/api/executive-reports/sprint/${sprintId}/export-csv`)).status()).toBe(404);
  });

  test('an anonymous retro card does not say who wrote it', async ({ page }) => {
    const content = `Too many meetings ${Date.now()}`;
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
    const sprintId = (await (await lead.get('/api/sprints')).json()).find((sprint: { isActive: boolean }) => sprint.isActive).id;
    const saved = await (await page.request.post('/api/retrospectives/cards', {
      data: { sprintId, category: 'DidntGoWell', content, authorId: memberId, isAnonymous: true }
    })).json();

    try {
      expect(JSON.stringify(saved)).not.toContain(memberId);
      await page.reload({ waitUntil: 'domcontentloaded' });
      await page.locator('.tab-btn', { hasText: 'Retro' }).first().click();
      const card = page.locator('app-retro').getByText(content);
      await expect(card).toBeVisible();
      await expect(page.locator('app-retro')).toContainText('Anonymous');
    } finally {
      await page.request.delete(`/api/retrospectives/cards/${saved.id}`);
    }
  });
});
