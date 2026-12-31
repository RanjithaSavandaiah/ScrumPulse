import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';
import { unlockScrumMaster } from './helpers';

test.describe('AI Coach', () => {
  test.beforeEach(async ({ page }) => {
    await page.request.post('/api/auth/join', {
      data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' }
    });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await page.locator('.tab-btn', { hasText: 'AI Coach' }).click();
    await expect(page.locator('.panel-title')).toBeVisible({ timeout: 10000 });
  });

  test('should keep individual insights away from developers', async ({ page }) => {
    await expect(page.locator('[data-testid="sprint-select"]')).toBeVisible({ timeout: 10000 });
    await expect(page.locator('[data-testid="tier-individual"]')).toHaveCount(0);

    const members = await (await page.request.get('/api/teammembers')).json();
    const memberId = members[0].id;

    const viaGet = await page.request.get(`/api/aicoach/individual/${memberId}`);
    const viaSuggest = await page.request.post('/api/aicoach/suggest', {
      data: { level: 'Individual', teamMemberId: memberId }
    });

    expect(viaGet.status()).toBe(403);
    expect(viaSuggest.status()).toBe(403);
  });

  test('should allow a Scrum Master to select developers and display 360 individual feedback', async ({ page }) => {
    await unlockScrumMaster(page);
    await page.locator('[data-testid="tier-individual"]').click();

    const picker = page.locator('.target-picker-bar');
    await expect(picker).toBeVisible({ timeout: 10000 });

    const devSelect = page.locator('[data-testid="dev-select"]');
    await expect(devSelect).toBeVisible();
    await expect(devSelect.locator('option').nth(1)).toBeAttached({ timeout: 15000 });
    await devSelect.selectOption({ index: 1 });

    await expect(page.locator('.insight-card')).toBeVisible({ timeout: 15000 });
  });

  test('answers a question in the chat', async ({ page }) => {
    const chatPanel = page.locator('app-copilot-chat');
    await expect(chatPanel).toBeVisible({ timeout: 10000 });

    const chatInput = chatPanel.locator('.chat-input');
    await chatInput.fill('What is our sprint velocity risk?');
    await chatPanel.locator('.btn-send').click();

    await expect(chatPanel.locator('.user-msg')).toContainText('What is our sprint velocity risk?');
    // The answer has to appear without another click.
    await expect(chatPanel.locator('.chat-message')).toHaveCount(3, { timeout: 15000 });
  });
});
