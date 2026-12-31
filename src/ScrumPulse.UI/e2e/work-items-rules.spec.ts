import { test, expect } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Rules for work items and sprints', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Work Items' }).click();
    await expect(page.locator('.work-items-section')).toBeVisible({ timeout: 15000 });
  });

  test('should enforce sprint date range validation where end date must be on or after start date', async ({ page }) => {
    const sprintModalBtn = page.locator('.section-header button', { hasText: 'Create Sprint' });
    await expect(sprintModalBtn).toBeVisible();
    await sprintModalBtn.click();

    await expect(page.locator('#sprintNameInput')).toBeVisible();

    await page.locator('#sprintNameInput').fill('Invalid Date Sprint Boundary Test');
    await page.locator('#sprintGoalTextarea').fill('Verify sprint date range validation banner');
    await page.locator('#sprintStartDateInput').fill('2026-12-15');
    await page.locator('#sprintEndDateInput').fill('2026-12-05');

    const dateBanner = page.locator('app-edit-sprint-modal .date-validation-banner');
    await expect(dateBanner).toBeVisible({ timeout: 5000 });
    await expect(dateBanner).toContainText('The end must not be before the start');

    const createBtn = page.locator('app-edit-sprint-modal button.btn-primary');
    await expect(createBtn).toBeDisabled();

    await page.locator('#sprintEndDateInput').fill('2026-12-25');
    await expect(dateBanner).not.toBeVisible({ timeout: 5000 });
    await expect(createBtn).toBeEnabled();

    await page.locator('app-edit-sprint-modal .close-btn').click();
    await expect(page.locator('#sprintNameInput')).not.toBeVisible({ timeout: 5000 });
  });

  test('should block User Story creation without acceptance criteria and show validation error', async ({ page }) => {
    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    await page.locator('.type-card', { hasText: 'User Story' }).click();

    const storyTitle = `User Story Without AC ${Date.now()}`;
    await page.locator('#workItemTitleInput').fill(storyTitle);
    await page.locator('#workItemDescTextarea').fill('Description without acceptance criteria');
    await page.locator('#workItemDoRTextarea').fill('');

    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();

    const errorAlert = page.locator('.validation-alert-banner');
    await expect(errorAlert).toBeVisible();
    await expect(errorAlert).toContainText('Acceptance criteria is mandatory to add user story');

    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    await page.locator('#workItemDoRTextarea').fill('Given valid credentials, When user signs in, Then dashboard is rendered');
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();

    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });
    const createdCard = page.locator('.work-item-card', { hasText: storyTitle });
    await expect(createdCard).toBeVisible({ timeout: 10000 });
  });

  test('should allow Developer to edit User Story but hide delete action', async ({ page }) => {
    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();

    const devStoryTitle = `Dev Editable Story ${Date.now()}`;
    await page.locator('.type-card', { hasText: 'User Story' }).click();
    await page.locator('#workItemTitleInput').fill(devStoryTitle);
    await page.locator('#workItemDescTextarea').fill('Created for developer editing test');
    await page.locator('#workItemDoRTextarea').fill('Given developer role, When editing, Then story updates');
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });

    const storyCard = page.locator('.work-item-card', { hasText: devStoryTitle });
    await expect(storyCard).toBeVisible({ timeout: 10000 });

    const roleSelect = page.locator('[data-testid="role-select"]');
    await expect(roleSelect).toBeVisible();
    await roleSelect.selectOption('Developer');
    await page.waitForTimeout(200);

    const editBtn = storyCard.locator('button.btn-edit', { hasText: 'Edit Story' });
    await expect(editBtn).toBeVisible();
    await editBtn.click();

    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    const deleteBtn = page.locator('app-add-work-item-modal .modal-footer .btn-danger', { hasText: 'Delete Story' });
    await expect(deleteBtn).not.toBeVisible();

    const updatedDevTitle = `${devStoryTitle} - Edited By Developer`;
    await page.locator('#workItemTitleInput').fill(updatedDevTitle);
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });

    const updatedCard = page.locator('.work-item-card', { hasText: updatedDevTitle });
    await expect(updatedCard).toBeVisible({ timeout: 10000 });
  });

  test('should validate mandatory title on Work Item and show meaningful success notification when added', async ({ page }) => {
    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    await page.locator('#workItemTitleInput').fill('');
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();

    const alertBanner = page.locator('app-add-work-item-modal .validation-alert-banner');
    await expect(alertBanner).toBeVisible();
    await expect(alertBanner).toContainText('Work item title is mandatory');
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    const validTitle = `Mandatory Test PBI ${Date.now()}`;
    await page.locator('#workItemTitleInput').fill(validTitle);
    await page.locator('.type-card', { hasText: 'Tech Task' }).click();
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();

    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });
    const successToast = page.locator('.confirmation-popup-card .popup-message', { hasText: `"${validTitle}" was added.` });
    await expect(successToast).toBeVisible({ timeout: 5000 });
  });

  test('should validate mandatory sprint name and show meaningful success notification when added', async ({ page }) => {
    const sprintModalBtn = page.locator('.section-header button', { hasText: 'Create Sprint' });
    await expect(sprintModalBtn).toBeVisible();
    await sprintModalBtn.click();

    await expect(page.locator('#sprintNameInput')).toBeVisible();

    await page.locator('#sprintNameInput').fill('');
    await page.locator('app-edit-sprint-modal button.btn-primary', { hasText: 'Create Sprint' }).click();

    const sprintAlert = page.locator('app-edit-sprint-modal .validation-alert-banner');
    await expect(sprintAlert).toBeVisible();
    await expect(sprintAlert).toContainText('Sprint name is mandatory');

    const validSprint = `Sprint Valid ${Date.now()}`;
    await page.locator('#sprintNameInput').fill(validSprint);
    await page.locator('app-edit-sprint-modal button.btn-primary', { hasText: 'Create Sprint' }).click();

    await expect(page.locator('#sprintNameInput')).not.toBeVisible({ timeout: 5000 });
    const sprintToast = page.locator('.confirmation-popup-card .popup-message', { hasText: `Sprint "${validSprint}" was added.` });
    await expect(sprintToast).toBeVisible({ timeout: 5000 });

    const sprintChip = page.locator('.sprint-filter-bar .sprint-chip', { hasText: validSprint });
    await expect(sprintChip).toBeVisible({ timeout: 10000 });
  });
});
