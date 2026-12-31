import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';
import { unlockScrumMaster } from './helpers';

test.describe('Multi-Squad Management & Tenant Context Switching', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
  });

  test('should create new squad as SM, validate empty fields, and switch squad context', async ({ page }) => {
    await unlockScrumMaster(page);

    const createSquadBtn = page.locator('.btn-squad-action');
    await expect(createSquadBtn).toBeVisible();
    await createSquadBtn.click();

    const modalCard = page.locator('.modal-overlay .modal-card');
    await expect(modalCard).toBeVisible();

    const submitCreateBtn = modalCard.locator('.modal-actions button', { hasText: 'Create Squad' });
    await submitCreateBtn.click();

    const errorBanner = modalCard.locator('.error-banner');
    await expect(errorBanner).toBeVisible();
    await expect(errorBanner).toContainText(/Squad name is (mandatory|required)/i);

    const timestamp = Date.now();
    const newSquadName = `FinTech Core Squad ${timestamp}`;
    await page.locator('#newSquadNameInput').fill(newSquadName);
    await page.locator('#newSquadDescInput').fill('High-frequency trading and ledger processing squad.');

    await submitCreateBtn.click();
    await expect(modalCard).not.toBeVisible({ timeout: 10000 });
    await expect(page.locator('app-confirmation-popup .confirmation-popup-card')).toBeVisible({ timeout: 5000 });

    const squadSelect = page.locator('#squadSelect');
    await expect(squadSelect).toBeVisible();
    await expect(squadSelect.locator('option', { hasText: newSquadName })).toBeAttached({ timeout: 10000 });

    await squadSelect.selectOption({ label: newSquadName });

    const selectedText = await squadSelect.locator('option:checked').textContent();
    expect(selectedText).toContain(newSquadName);

    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(squadSelect.locator('option', { hasText: newSquadName })).toBeAttached({ timeout: 10000 });
    await expect(squadSelect.locator('option:checked')).toContainText(newSquadName);
  });

  test('should open join modal as developer, validate empty join code, and handle invalid code', async ({ page }) => {
    const roleSelect = page.locator('[data-testid="role-select"]');
    await roleSelect.selectOption('Developer');

    const squadSelect = page.locator('#squadSelect');
    await squadSelect.selectOption('__join__');

    const modalCard = page.locator('.modal-overlay .modal-card');
    await expect(modalCard).toBeVisible();

    await expect(modalCard.locator('h3')).toContainText('Join a squad');

    const submitJoinBtn = modalCard.locator('.modal-actions button', { hasText: 'Join Squad' });
    await submitJoinBtn.click();

    const errorBanner = modalCard.locator('.error-banner');
    await expect(errorBanner).toBeVisible();
    await expect(errorBanner).toContainText(/Join code is (mandatory|required)/i);

    await page.locator('#joinCodeInputField').fill('NONEXISTENT_9999');
    await submitJoinBtn.click();
    await expect(errorBanner).toBeVisible({ timeout: 5000 });

    await modalCard.locator('.btn-close').click();
    await expect(modalCard).not.toBeVisible();
  });

  test('should retain squad dropdown selection across page refresh and support All Squads', async ({ page }) => {
    const squadSelect = page.locator('#squadSelect');

    // The squads are only listed to somebody who has joined one
    await page.request.post('/api/auth/join', { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Anna' } });
    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(squadSelect).not.toHaveValue('');

    const targetSquadId = await squadSelect.inputValue();
    const targetSquadName = await squadSelect.locator('option:checked').textContent();
    expect(targetSquadId).toBeTruthy();

    await squadSelect.selectOption({ value: targetSquadId! });
    expect(await squadSelect.locator('option:checked').textContent()).toBe(targetSquadName);

    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(squadSelect).toBeVisible();
    await expect(squadSelect.locator('option:checked')).toHaveText(targetSquadName!, { timeout: 10000 });

    await squadSelect.selectOption({ value: '' });
    expect(await squadSelect.locator('option:checked').textContent()).toContain('All Squads (Default)');

    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(squadSelect).toBeVisible();
    await expect(squadSelect.locator('option:checked')).toHaveText(/All Squads \(Default\)/, { timeout: 10000 });
  });
});
