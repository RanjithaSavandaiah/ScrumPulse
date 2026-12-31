import { test, expect } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Work Items & Sprints End-to-End Lifecycle', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Work Items' }).click();
    await expect(page.locator('.work-items-section')).toBeVisible({ timeout: 15000 });
  });

  test('should create, advance, edit quality gates, and delete a work item', async ({ page }) => {
    const uniqueTitle = `E2E PBI ${Date.now()}`;

    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();

    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    await page.locator('.type-card', { hasText: 'User Story' }).click();

    await page.locator('#workItemTitleInput').fill(uniqueTitle);
    await page.locator('#workItemDescTextarea').fill('Comprehensive automated end to end verification story.');
    await page.locator('#workItemDoRTextarea').fill('Given automated test execution, When clicked, Then success.');

    await page.locator('.points-selector .point-btn', { hasText: '5' }).click();
    await page.locator('#workItemHoursInput').fill('12');

    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible();

    const createdCard = page.locator('.work-item-card', { hasText: uniqueTitle });
    await expect(createdCard).toBeVisible({ timeout: 10000 });
    await expect(createdCard.locator('.pts-badge')).toContainText('5 Pts');
    await expect(createdCard.locator('.hours-badge')).toContainText('12h');

    const pickUpBtn = createdCard.locator('button', { hasText: 'Pick up' });
    if (await pickUpBtn.isVisible()) {
      await pickUpBtn.click();
      await expect(createdCard.locator('.status-badge')).toContainText(/InProgress|In Progress/, { timeout: 10000 });
    }

    await createdCard.locator('button', { hasText: 'Quality gates' }).click();
    const gatesContent = page.locator('app-quality-gates-modal .modal-content');
    await expect(gatesContent).toBeVisible();

    await page.locator('#gateDorAcceptanceCriteria').check();
    await page.locator('#gateDodUnitTests').check();
    await gatesContent.locator('button', { hasText: 'Save Gates' }).click();
    await expect(gatesContent).not.toBeVisible();

    await createdCard.locator('button.btn-edit').click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    const updatedTitle = `${uniqueTitle} - Updated`;
    await page.locator('#workItemTitleInput').fill(updatedTitle);
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible();

    const updatedCard = page.locator('.work-item-card', { hasText: updatedTitle });
    await expect(updatedCard).toBeVisible({ timeout: 10000 });

    await updatedCard.locator('button.btn-edit').click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();
    await page.locator('app-add-work-item-modal .modal-footer .btn-danger', { hasText: 'Delete Story' }).click();

    const confirmDeleteModal = page.locator('app-add-work-item-modal app-confirm-modal .modal-box');
    await expect(confirmDeleteModal).toBeVisible();

    await confirmDeleteModal.locator('.btn-secondary').click();
    await expect(confirmDeleteModal).not.toBeVisible({ timeout: 5000 });
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    await page.locator('app-add-work-item-modal .modal-footer .btn-danger', { hasText: 'Delete Story' }).click();
    await expect(confirmDeleteModal).toBeVisible();
    await confirmDeleteModal.locator('button.btn-confirm-action', { hasText: 'Delete Story' }).click();

    await expect(page.locator('#workItemTitleInput')).not.toBeVisible();
    await expect(page.locator('app-confirmation-popup .confirmation-popup-card', { hasText: 'Work Item Deleted' })).toBeVisible({ timeout: 5000 });

    await expect(page.locator('.work-item-card', { hasText: updatedTitle })).not.toBeVisible({ timeout: 10000 });
  });

  test('should create sprint, add user story into sprint, edit and delete story, edit sprint goal, and delete sprint', async ({ page }) => {
    const timestamp = Date.now();
    const sprintName = `Sprint E2E ${timestamp}`;
    const sprintGoal = `Comprehensive E2E sprint goal deliverable ${timestamp}`;
    const updatedSprintGoal = `Updated sprint goal with extended targets ${timestamp}`;
    const storyTitle = `PBI in Sprint ${timestamp}`;
    const updatedStoryTitle = `${storyTitle} - Refined`;

    const sprintModalBtn = page.locator('.section-header button', { hasText: 'Create Sprint' });
    await expect(sprintModalBtn).toBeVisible();
    await sprintModalBtn.click();

    await expect(page.locator('#sprintNameInput')).toBeVisible();
    await expect(page.locator('#sprintGoalTextarea')).toBeVisible();
    await expect(page.locator('#sprintStartDateInput')).toBeVisible();
    await expect(page.locator('#sprintEndDateInput')).toBeVisible();

    await page.locator('#sprintNameInput').fill(sprintName);
    await page.locator('#sprintGoalTextarea').fill(sprintGoal);

    await page.locator('app-edit-sprint-modal button.btn-primary', { hasText: 'Create Sprint' }).click();
    await expect(page.locator('#sprintNameInput')).not.toBeVisible();

    const sprintChip = page.locator('.sprint-filter-bar .sprint-chip', { hasText: sprintName });
    await expect(sprintChip).toBeVisible({ timeout: 10000 });
    await sprintChip.click();

    const goalBanner = page.locator('.sprint-goal-banner');
    await expect(goalBanner).toBeVisible({ timeout: 10000 });
    await expect(goalBanner.locator('.sprint-name-chip')).toContainText(sprintName);
    await expect(goalBanner.locator('.goal-text')).toContainText(sprintGoal);

    const addStoryBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addStoryBtn).toBeVisible();
    await addStoryBtn.click();

    await expect(page.locator('#workItemTitleInput')).toBeVisible();
    await page.locator('.type-card', { hasText: 'User Story' }).click();
    await page.locator('#workItemTitleInput').fill(storyTitle);
    await page.locator('#workItemDescTextarea').fill('PBI created specifically inside newly provisioned sprint.');
    await page.locator('#workItemDoRTextarea').fill('Given new sprint, When user story added, Then criteria met.');
    await page.locator('.points-selector .point-btn', { hasText: '8' }).click();
    await page.locator('#workItemHoursInput').fill('16');
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible();

    const storyCard = page.locator('.work-item-card', { hasText: storyTitle });
    await expect(storyCard).toBeVisible({ timeout: 10000 });
    await expect(storyCard.locator('.pts-badge')).toContainText('8 Pts');

    await storyCard.locator('button.btn-edit').click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();
    await page.locator('#workItemTitleInput').fill(updatedStoryTitle);
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible();

    const updatedStoryCard = page.locator('.work-item-card', { hasText: updatedStoryTitle });
    await expect(updatedStoryCard).toBeVisible({ timeout: 10000 });

    await updatedStoryCard.locator('button.btn-edit').click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();
    await page.locator('app-add-work-item-modal .modal-footer .btn-danger', { hasText: 'Delete Story' }).click();

    const sprintConfirmDeleteModal = page.locator('app-add-work-item-modal app-confirm-modal .modal-box');
    await expect(sprintConfirmDeleteModal).toBeVisible();
    await sprintConfirmDeleteModal.locator('button.btn-confirm-action', { hasText: 'Delete Story' }).click();

    await expect(page.locator('#workItemTitleInput')).not.toBeVisible();
    await expect(page.locator('app-confirmation-popup .confirmation-popup-card', { hasText: 'Work Item Deleted' })).toBeVisible({ timeout: 5000 });
    await expect(page.locator('.work-item-card', { hasText: updatedStoryTitle })).not.toBeVisible({ timeout: 10000 });

    await goalBanner.locator('.btn-edit-goal').click();
    await expect(page.locator('#sprintGoalTextarea')).toBeVisible();
    await page.locator('#sprintGoalTextarea').fill(updatedSprintGoal);
    await page.locator('app-edit-sprint-modal button.btn-primary', { hasText: 'Save sprint' }).click();
    await expect(page.locator('#sprintGoalTextarea')).not.toBeVisible();

    await expect(goalBanner.locator('.goal-text')).toContainText(updatedSprintGoal);

    await goalBanner.locator('.btn-edit-goal').click();
    await expect(page.locator('#sprintNameInput')).toBeVisible();
    await page.locator('app-edit-sprint-modal button.btn-danger', { hasText: 'Delete Sprint' }).click();

    const confirmModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmModal).toBeVisible();

    await confirmModal.locator('.btn-secondary').click();
    await expect(confirmModal).not.toBeVisible({ timeout: 5000 });
    await expect(sprintChip).toBeVisible();

    await page.locator('app-edit-sprint-modal button.btn-danger', { hasText: 'Delete Sprint' }).click();
    await expect(confirmModal).toBeVisible();
    await confirmModal.locator('button.btn-confirm-action', { hasText: 'Delete Sprint' }).click();
    await expect(confirmModal).not.toBeVisible();

    await expect(sprintChip).not.toBeVisible({ timeout: 10000 });
  });

  test('should create Bug work item assigned to a specific team member, verify type pill and assignee, and delete', async ({ page }) => {
    const timestamp = Date.now();
    const bugTitle = `Critical Token Expiry Defect ${timestamp}`;

    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    const bugCard = page.locator('app-add-work-item-modal .type-card', { hasText: 'Bug Fix' });
    await expect(bugCard).toBeVisible();
    await bugCard.click();
    await expect(bugCard).toHaveClass(/selected/);

    await page.locator('#workItemTitleInput').fill(bugTitle);
    await page.locator('#workItemDescTextarea').fill('Session invalidates unexpectedly during active API request.');

    const assigneeSelect = page.locator('#workItemAssigneeSelect');
    const options = await assigneeSelect.locator('option').all();
    let assignedMemberName = '';
    if (options.length > 1) {
      const value = await options[1].getAttribute('value');
      const text = await options[1].textContent();
      assignedMemberName = text ? text.split('(')[0].trim() : '';
      if (value) await assigneeSelect.selectOption(value);
    }

    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });

    const card = page.locator('.work-item-card', { hasText: bugTitle });
    await expect(card).toBeVisible({ timeout: 10000 });

    const typeBadge = card.locator('.header-left .glass-badge').first();
    await expect(typeBadge).toContainText(/Bug/i);
    await expect(typeBadge).not.toContainText('UserStory');

    if (assignedMemberName) {
      await expect(card.locator('.assignee-text')).toContainText(assignedMemberName);
    }

    await card.locator('button.btn-edit').click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();
    await page.locator('app-add-work-item-modal .modal-footer .btn-danger', { hasText: 'Delete Story' }).click();

    const confirmModal = page.locator('app-add-work-item-modal app-confirm-modal .modal-box');
    await expect(confirmModal).toBeVisible();
    await confirmModal.locator('button.btn-confirm-action', { hasText: 'Delete Story' }).click();

    await expect(page.locator('#workItemTitleInput')).not.toBeVisible({ timeout: 5000 });
    await expect(page.locator('.work-item-card', { hasText: bugTitle })).not.toBeVisible({ timeout: 10000 });
  });

  test('should dynamically adapt How the commitment is calculated in estimation guide when SM configures daily working hours (8.5h vs 8.0h vs 9.0h)', async ({ page }) => {
    const sprintModalBtn = page.locator('.section-header button', { hasText: 'Create Sprint' });
    await expect(sprintModalBtn).toBeVisible();
    await sprintModalBtn.click();

    await expect(page.locator('#sprintNameInput')).toBeVisible();

    const guideBtn = page.locator('app-edit-sprint-modal .btn-guide-link');
    await expect(guideBtn).toBeVisible();
    await guideBtn.click();

    const matrixModal = page.locator('app-estimation-matrix-modal .modal-box');
    await expect(matrixModal).toBeVisible();

    const formulaBox = matrixModal.locator('.formula-box code');
    await expect(formulaBox).toContainText('8.5 hrs/pt');

    await matrixModal.locator('.close-btn').click();
    await expect(matrixModal).not.toBeVisible({ timeout: 5000 });

    await page.locator('app-edit-sprint-modal .preset-pill', { hasText: '8.0h' }).click();

    await guideBtn.click();
    await expect(matrixModal).toBeVisible();
    await expect(formulaBox).toContainText('8.0 hrs/pt');

    await matrixModal.locator('.close-btn').click();
    await expect(matrixModal).not.toBeVisible({ timeout: 5000 });

    await page.locator('app-edit-sprint-modal .preset-pill', { hasText: '9.0h' }).click();

    await guideBtn.click();
    await expect(matrixModal).toBeVisible();
    await expect(formulaBox).toContainText('9.0 hrs/pt');

    await matrixModal.locator('.close-btn').click();
    await expect(matrixModal).not.toBeVisible({ timeout: 5000 });
    await page.locator('app-edit-sprint-modal .close-btn').click();
    await expect(page.locator('#sprintNameInput')).not.toBeVisible({ timeout: 5000 });
  });

  test('should accurately advance stages from Pick Up through Done, displaying actual working hours on completed steps and NEVER keeping previous steps Active', async ({ page }) => {
    const uniqueTitle = `Stage Timing E2E ${Date.now()}`;

    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();
    await expect(page.locator('#workItemTitleInput')).toBeVisible();

    await page.locator('.type-card', { hasText: 'User Story' }).click();
    await page.locator('#workItemTitleInput').fill(uniqueTitle);
    await page.locator('#workItemDescTextarea').fill('Working hours latency progression E2E verification.');
    await page.locator('#workItemDoRTextarea').fill('Given realistic working hours, Then previous steps are never Active.');
    await page.getByRole('button', { name: '3', exact: true }).click();
    await page.locator('app-add-work-item-modal .modal-footer .btn-save').click();
    await expect(page.locator('#workItemTitleInput')).not.toBeVisible();

    const createdCard = page.locator('.work-item-card', { hasText: uniqueTitle });
    await expect(createdCard).toBeVisible({ timeout: 10000 });

    const pickUpBtn = createdCard.locator('button', { hasText: 'Pick up' });
    await expect(pickUpBtn).toBeVisible();
    await pickUpBtn.click();
    await expect(createdCard.locator('.status-badge')).toContainText(/InProgress|In Progress/, { timeout: 10000 });

    const step1Val = createdCard.locator('.stage-step').nth(0).locator('.step-val');
    const step2Val = createdCard.locator('.stage-step').nth(1).locator('.step-val');
    await expect(step1Val).toContainText(/latency/);
    await expect(step1Val).not.toContainText('Active');
    await expect(step2Val).toHaveText('Active');

    const createPrBtn = createdCard.locator('button', { hasText: 'Create PR' });
    await expect(createPrBtn).toBeVisible();
    await createPrBtn.click();
    await page.locator('#prUrlInput').fill('https://github.com/fikacoders/shop/pull/42');
    await expect(page.locator('#prNumberInput')).toHaveValue('#42');
    await page.getByRole('button', { name: 'Save and continue' }).click();
    await expect(createdCard.locator('.status-badge')).toContainText(/PrCreated|PR Created/, { timeout: 10000 });
    await expect(createdCard.locator('.pr-banner a')).toHaveAttribute('href', 'https://github.com/fikacoders/shop/pull/42');

    const step3Val = createdCard.locator('.stage-step').nth(2).locator('.step-val');
    await expect(step2Val).toContainText(/dev/);
    await expect(step2Val).not.toContainText('Active');
    await expect(step3Val).toHaveText('Active');

    const approvePrBtn = createdCard.locator('button', { hasText: 'Approve PR' });
    await expect(approvePrBtn).toBeVisible();
    await approvePrBtn.click();
    await expect(createdCard.locator('.status-badge')).toContainText(/PrApproved|PR Approved/, { timeout: 10000 });

    const step4Val = createdCard.locator('.stage-step').nth(3).locator('.step-val');
    await expect(step3Val).toContainText(/review/);
    await expect(step3Val).not.toContainText('Active');
    await expect(step4Val).toHaveText('Active');

    const mergeBtn = createdCard.locator('button', { hasText: 'Merge to Master' });
    await expect(mergeBtn).toBeVisible();
    await mergeBtn.click();
    await expect(createdCard.locator('.status-badge')).toContainText(/Merged/, { timeout: 10000 });

    const step5Val = createdCard.locator('.stage-step').nth(4).locator('.step-val');
    await expect(step4Val).toContainText(/merge/);
    await expect(step4Val).not.toContainText('Active');
    await expect(step5Val).toHaveText('Active');

    const startQaBtn = createdCard.locator('button', { hasText: 'Start QA' });
    await expect(startQaBtn).toBeVisible();
    await startQaBtn.click();
    await expect(createdCard.locator('.status-badge')).toContainText(/InQa|In QA Testing/, { timeout: 10000 });
    await expect(step5Val).toHaveText('Active');

    await createdCard.locator('button', { hasText: 'Quality gates' }).click();
    const gatesContent = page.locator('app-quality-gates-modal .modal-content');
    await expect(gatesContent).toBeVisible();
    await page.locator('#gateDodUnitTests').check();
    await page.locator('#gateDodPeerReview').check();
    await page.locator('#gateDodMergedMaster').check();
    await page.locator('#gateDodStagingVerified').check();
    await gatesContent.locator('button', { hasText: 'Save Gates' }).click();
    await expect(gatesContent).not.toBeVisible();

    const markDoneBtn = createdCard.locator('button', { hasText: 'Mark Done' });
    await expect(markDoneBtn).toBeVisible();
    await markDoneBtn.click();
    await expect(createdCard.locator('.status-badge')).toContainText(/Done/, { timeout: 10000 });

    const allStepVals = await createdCard.locator('.step-val').allTextContents();
    for (const value of allStepVals) {
      expect(value).not.toContain('Active');
    }

    const step6Val = createdCard.locator('.stage-step').nth(5).locator('.step-val');
    await expect(step6Val).toContainText(/total/);
  });
});
