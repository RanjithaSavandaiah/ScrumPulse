import { Page, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

export async function unlockScrumMaster(page: Page): Promise<void> {
  await page.request.post('/api/auth/join', {
    data: { joinCode: DEMO_JOIN_CODE, displayName: 'Scrum Master' }
  });

  const roleSelect = page.locator('[data-testid="role-select"]');
  await expect(roleSelect).toBeVisible({ timeout: 15000 });

  const lockBtn = page.locator('.btn-sm-locked');
  if (await lockBtn.isVisible()) {
    return;
  }

  const currentRole = await roleSelect.inputValue();
  if (currentRole === 'ScrumMaster') {
    await roleSelect.selectOption('Developer');
    await page.waitForTimeout(100);
  }

  await roleSelect.selectOption('ScrumMaster');
  const pinModal = page.locator('.pin-modal-box');
  await expect(pinModal).toBeVisible({ timeout: 5000 });

  for (const digit of ['1', '2', '3', '4']) {
    const key = page.locator(`.keypad-grid .key-btn:has-text("${digit}")`);
    await expect(key).toBeVisible({ timeout: 5000 });
    await key.click();
  }

  // Fast CI runners can hit the rate limit, so try once more.
  const errorAlert = page.locator('.pin-error-alert');
  if (await errorAlert.isVisible({ timeout: 1500 }).catch(() => false)) {
    await page.waitForTimeout(2000);
    const clearBtn = page.locator('.keypad-grid .key-btn:has-text("CLR")');
    if (await clearBtn.isVisible()) {
      await clearBtn.click();
    }
    for (const digit of ['1', '2', '3', '4']) {
      await page.locator(`.keypad-grid .key-btn:has-text("${digit}")`).click();
    }
  }

  await expect(page.locator('app-sm-pin-modal')).not.toBeVisible({ timeout: 10000 });
  await expect(page.locator('.btn-sm-locked')).toBeVisible({ timeout: 10000 });
}

export interface Squad {
  id: string;
  name: string;
  joinCode: string;
  members: { id: string; name: string }[];
  sprint: { id: string; name: string };
  /** Sends a request as the Scrum Master of this squad and returns the answer. */
  api: (method: 'get' | 'post' | 'put' | 'delete', path: string, data?: object) => Promise<any>;
}

const daysFromNow = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();

/** Creates a squad with Anna (developer), Bob (QA) and one sprint, without opening a page. */
export async function createSquad(page: Page): Promise<Squad> {
  await page.request.post('/api/auth/join', { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Lead' } });
  await expect(async () => {
    expect((await page.request.post('/api/auth/verify-pin', { data: { pin: '1234' } })).ok()).toBeTruthy();
  }).toPass({ timeout: 10000 });

  const api: Squad['api'] = async (method, path, data) => {
    const response = await page.request[method](path, { data });
    expect(response.ok(), `${method} ${path} answered ${response.status()}`).toBeTruthy();
    return response.status() === 204 ? undefined : response.json();
  };

  const team = await api('post', '/api/teams', { name: `Squad ${Date.now()}` });
  await api('put', `/api/auth/squad/${team.id}`);
  const members = [
    await api('post', '/api/teammembers', { name: 'Anna Berg', email: 'anna@example.com', role: 'Developer' }),
    await api('post', '/api/teammembers', { name: 'Bob Lund', email: 'bob@example.com', role: 'QaEngineer' })
  ];
  const sprint = await api('post', '/api/sprints', { name: 'Sprint One', goal: 'Ship it', startDate: daysFromNow(-7), endDate: daysFromNow(7), isActive: true, committedStoryPoints: 20 });

  return { id: team.id, name: team.name, joinCode: team.joinCode, members, sprint, api };
}

/** Opens the app on one tab. The squad's data has to be in place already. */
export async function openTab(page: Page, tab: string, role: 'lead' | 'developer' = 'lead'): Promise<void> {
  await page.goto('/app', { waitUntil: 'domcontentloaded' });
  await expect(page.locator('#squadSelect')).not.toHaveValue('');
  if (role === 'lead') {
    await page.locator('#roleSelect').selectOption('ScrumMaster');
    await expect(page.locator('.pin-modal-box')).toBeVisible();
    for (const digit of '1234') await page.locator('.keypad-grid').getByRole('button', { name: digit, exact: true }).click();
    await expect(page.locator('.btn-sm-locked')).toBeVisible();
  }
  await page.locator('.tab-btn', { hasText: tab }).click();
}

/** The message in the corner after something was saved, or was not. */
export const toast = (page: Page) => page.locator('.confirmation-popup-card');
