import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

test.describe('Scrum Master PIN Security & Role Interception', () => {
  test.beforeEach(async ({ page }) => {
    await page.request.post('/api/auth/join', {
      data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' }
    });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
  });

  test('should default role to Developer and intercept switching to Scrum Master', async ({ page }) => {
    const roleSelect = page.locator('[data-testid="role-select"]');
    await expect(roleSelect).toBeVisible();

    await expect(roleSelect).toHaveValue('Developer');

    await roleSelect.selectOption('ScrumMaster');

    const modalBox = page.locator('.pin-modal-box');
    await expect(modalBox).toBeVisible();
    await expect(page.locator('.pin-title')).toContainText('Scrum Master PIN');

    await expect(roleSelect).toHaveValue('Developer');

    await expect(page.locator('body')).not.toContainText('Master PIN: 1234');
  });

  test('should reject invalid PIN and show error alert', async ({ page }) => {
    await page.locator('[data-testid="role-select"]').selectOption('ScrumMaster');

    const key9 = page.locator('.keypad-grid .key-btn', { hasText: '9' });
    await key9.click();
    await key9.click();
    await key9.click();
    await key9.click();

    const errorAlert = page.locator('.pin-error-alert');
    await expect(errorAlert).toBeVisible();
    await expect(errorAlert).toContainText('That PIN is not correct');
  });

  test('should authenticate with PIN 1234 and unlock SM privileges', async ({ page }) => {
    await page.locator('[data-testid="role-select"]').selectOption('ScrumMaster');

    await page.locator('.keypad-grid .key-btn', { hasText: '1' }).click();
    await page.locator('.keypad-grid .key-btn', { hasText: '2' }).click();
    await page.locator('.keypad-grid .key-btn', { hasText: '3' }).click();
    await page.locator('.keypad-grid .key-btn', { hasText: '4' }).click();

    await expect(page.locator('app-sm-pin-modal')).not.toBeVisible();
    await expect(page.locator('[data-testid="role-select"]')).toHaveValue('ScrumMaster');

    const lockBtn = page.locator('.btn-sm-locked');
    await expect(lockBtn).toBeVisible();
    await expect(lockBtn).toContainText('Unlocked');

    await lockBtn.click();
    await expect(page.locator('[data-testid="role-select"]')).toHaveValue('Developer');
  });
});
