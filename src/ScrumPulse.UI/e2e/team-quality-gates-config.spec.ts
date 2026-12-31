import { test, expect } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Scrum Master Team DoR & DoD Quality Gates Configuration', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Work Items' }).click();
    await expect(page.locator('.work-items-section')).toBeVisible({ timeout: 15000 });
  });

  test('should allow Scrum Master to configure team DoR/DoD gates, verify they appear dynamically on work items, and enforce role permissions', async ({ page }) => {
    const timestamp = Date.now();
    const customDorTitle = `SecOps Threat Model Review ${timestamp}`;
    const customDodTitle = `Zero Critical Vulnerabilities ${timestamp}`;
    const storyTitle = `E2E Quality Gates Verified Story ${timestamp}`;

    const toolbarConfigureBtn = page.locator('.btn-configure-gates', { hasText: 'Quality gates' });
    await expect(toolbarConfigureBtn).toBeVisible({ timeout: 10000 });
    await toolbarConfigureBtn.click();

    const configModal = page.locator('app-configure-gates-modal .modal-content');
    await expect(configModal).toBeVisible({ timeout: 5000 });
    await expect(configModal.locator('.modal-title')).toContainText('Quality gates');

    await expect(configModal.locator('.gate-tab-btn', { hasText: 'Definition of Ready (DoR)' })).toHaveClass(/active/);
    await configModal.locator('#newCriterionLabel').fill(customDorTitle);
    await configModal.locator('#newCriterionDesc').fill('Threat model reviewed and approved by AppSec lead');
    await configModal.locator('button', { hasText: 'Add to DOR' }).click();

    const addedDorRow = configModal.locator('.criterion-row', { hasText: customDorTitle });
    await expect(addedDorRow).toBeVisible();

    await configModal.locator('.gate-tab-btn', { hasText: 'Definition of Done (DoD)' }).click();
    await expect(configModal.locator('.gate-tab-btn', { hasText: 'Definition of Done (DoD)' })).toHaveClass(/active/);
    await configModal.locator('#newCriterionLabel').fill(customDodTitle);
    await configModal.locator('#newCriterionDesc').fill('Automated SAST/DAST scan shows zero high/critical CVEs');
    await configModal.locator('button', { hasText: 'Add to DOD' }).click();

    const addedDodRow = configModal.locator('.criterion-row', { hasText: customDodTitle });
    await expect(addedDodRow).toBeVisible();

    await configModal.locator('.modal-footer button.btn-save').click();
    await expect(configModal).not.toBeVisible({ timeout: 10000 });

    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    await page.locator('.type-card', { hasText: 'User Story' }).click();
    await page.locator('#workItemTitleInput').fill(storyTitle);
    await page.locator('#workItemDescTextarea').fill('Story created to verify dynamic DoR & DoD quality gates persistence.');
    await page.locator('#workItemDoRTextarea').fill('Given custom gates configured, When opened, Then custom gates show up.');
    await page.getByRole('button', { name: '3', exact: true }).click();
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });

    const card = page.locator('.work-item-card', { hasText: storyTitle });
    await expect(card).toBeVisible({ timeout: 10000 });

    await card.locator('button', { hasText: 'Quality gates' }).click();
    const gatesModal = page.locator('app-quality-gates-modal .modal-content');
    await expect(gatesModal).toBeVisible({ timeout: 5000 });

    const dorLabel = gatesModal.locator('.gate-label-wrap', { hasText: customDorTitle });
    await expect(dorLabel).toBeVisible();
    const dodLabel = gatesModal.locator('.gate-label-wrap', { hasText: customDodTitle });
    await expect(dodLabel).toBeVisible();

    const inModalConfigureBtn = gatesModal.locator('.btn-configure-standards', { hasText: 'Change the list' });
    await expect(inModalConfigureBtn).toBeVisible();

    const customDorCheckbox = gatesModal.locator('.gate-checkbox', { hasText: customDorTitle }).locator('input[type="checkbox"]');
    await customDorCheckbox.check();
    expect(await customDorCheckbox.isChecked()).toBe(true);

    const customDodCheckbox = gatesModal.locator('.gate-checkbox', { hasText: customDodTitle }).locator('input[type="checkbox"]');
    await customDodCheckbox.check();
    expect(await customDodCheckbox.isChecked()).toBe(true);

    await gatesModal.locator('button', { hasText: 'Save Gates' }).click();
    await expect(gatesModal).not.toBeVisible({ timeout: 5000 });

    await card.locator('button', { hasText: 'Quality gates' }).click();
    await expect(gatesModal).toBeVisible({ timeout: 5000 });
    await expect(customDorCheckbox).toBeChecked();
    await expect(customDodCheckbox).toBeChecked();

    await gatesModal.locator('button', { hasText: 'Cancel' }).click();
    await expect(gatesModal).not.toBeVisible({ timeout: 5000 });

    const roleSelect = page.locator('[data-testid="role-select"]');
    await roleSelect.selectOption('Developer');
    await page.waitForTimeout(300);

    await expect(page.locator('.btn-configure-gates', { hasText: 'Quality gates' })).not.toBeVisible();

    await card.locator('button', { hasText: 'Quality gates' }).click();
    await expect(gatesModal).toBeVisible({ timeout: 5000 });
    await expect(gatesModal.locator('.btn-configure-standards')).not.toBeVisible();

    await gatesModal.locator('button', { hasText: 'Save Gates' }).click();
    await expect(gatesModal).not.toBeVisible({ timeout: 5000 });

    await roleSelect.selectOption('ScrumMaster');
    await page.waitForTimeout(200);

    await card.locator('button.btn-edit').click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();
    await page.locator('app-add-work-item-modal .modal-footer .btn-danger', { hasText: 'Delete Story' }).click();

    const confirmDeleteModal = page.locator('app-add-work-item-modal app-confirm-modal .modal-box');
    await expect(confirmDeleteModal).toBeVisible();
    await confirmDeleteModal.locator('button.btn-confirm-action', { hasText: 'Delete Story' }).click();

    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });
    await expect(card).not.toBeVisible({ timeout: 10000 });
  });
});
