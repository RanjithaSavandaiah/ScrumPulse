import { test, expect } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Team Roster & Leave Capacity Management Lifecycle', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
  });

  test('should add new squad member and remove member via confirm modal', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Team Roster' }).click();
    await expect(page.locator('.team-roster-section')).toBeVisible({ timeout: 15000 });

    const timestamp = Date.now();
    const newMemberName = `E2E Engineer ${timestamp}`;

    const addMemberBtn = page.locator('.team-roster-section button', { hasText: 'Add Team Member' });
    await expect(addMemberBtn).toBeVisible();
    await addMemberBtn.click();

    await expect(page.locator('#newMemberNameInput')).toBeVisible();

    const devRoleCard = page.locator('.role-card', { hasText: 'Developer' });
    if (await devRoleCard.isVisible()) {
      await devRoleCard.click();
    }

    await page.locator('#newMemberNameInput').fill(newMemberName);

    await page.locator('.modal-footer .btn-save').click();
    await expect(page.locator('#newMemberNameInput')).not.toBeVisible({ timeout: 5000 });

    const memberCard = page.locator('.member-card', { hasText: newMemberName });
    await expect(memberCard).toBeVisible({ timeout: 10000 });

    const deleteBtn = memberCard.locator('.delete-btn');
    await expect(deleteBtn).toBeVisible();
    await deleteBtn.click();

    const confirmModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmModal).toBeVisible();
    await expect(confirmModal).toContainText('Remove member?');

    await confirmModal.locator('.btn-secondary').click();
    await expect(confirmModal).not.toBeVisible({ timeout: 5000 });
    await expect(memberCard).toBeVisible();

    await deleteBtn.click();
    await expect(confirmModal).toBeVisible();
    const confirmBtn = page.locator('.btn-confirm-action', { hasText: 'Remove Member' });
    await expect(confirmBtn).toBeVisible();
    await confirmBtn.click();
    await expect(confirmBtn).not.toBeVisible({ timeout: 5000 });

    await expect(page.locator('.member-card', { hasText: newMemberName })).not.toBeVisible({ timeout: 10000 });
  });

  test('should book planned leave and delete leave record', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('.capacity-section')).toBeVisible({ timeout: 15000 });

    const bookLeaveBtn = page.locator('.capacity-section .section-header button', { hasText: 'Book leave' });
    await expect(bookLeaveBtn).toBeVisible();
    await bookLeaveBtn.click();

    await expect(page.locator('#leaveMemberSelect')).toBeVisible();

    const memberSelect = page.locator('#leaveMemberSelect');
    const options = await memberSelect.locator('option').all();
    if (options.length > 1) {
      const value = await options[1].getAttribute('value');
      if (value) await memberSelect.selectOption(value);
    }

    const today = new Date().toISOString().split('T')[0];
    await page.locator('#leaveStartDateInput').fill(today);
    await page.locator('#leaveEndDateInput').fill(today);

    const sickLeaveBtn = page.locator('app-book-leave-modal .type-card', { hasText: 'Sick Leave' });
    await expect(sickLeaveBtn).toBeVisible();
    await sickLeaveBtn.click();
    await expect(sickLeaveBtn).toHaveClass(/selected/);

    const presetChip = page.locator('.preset-chip', { hasText: 'Medical Checkup / Sick Leave' });
    if (await presetChip.isVisible()) {
      await presetChip.click();
    }

    const saveBtn = page.locator('app-book-leave-modal .btn-save');
    await expect(saveBtn).toBeEnabled();
    await saveBtn.click();
    await expect(page.locator('#leaveMemberSelect')).not.toBeVisible({ timeout: 5000 });

    await expect(page.locator('app-confirmation-popup .confirmation-popup-card', { hasText: 'Sick Leave' })).toBeVisible({ timeout: 5000 });

    const leaveRow = page.locator('.leaves-table .leave-row').first();
    await expect(leaveRow).toBeVisible({ timeout: 10000 });

    const leaveTypePill = leaveRow.locator('.leave-type-pill');
    await expect(leaveTypePill).toContainText('Sick Leave');
    await expect(leaveTypePill).not.toContainText('Privilege');

    const deleteLeaveBtn = leaveRow.locator('.delete-btn');
    await expect(deleteLeaveBtn).toBeVisible();
    await deleteLeaveBtn.click();

    const confirmBtn = page.locator('.btn-confirm-action', { hasText: 'Delete leave?' });
    await expect(confirmBtn).toBeVisible();
    await confirmBtn.click();
    await expect(confirmBtn).not.toBeVisible({ timeout: 5000 });
  });

  test('the capacity summary counts leave as soon as it is booked', async ({ page }) => {
    const sprint = (await (await page.request.get('/api/sprints')).json()).find((item: { isActive: boolean }) => item.isActive);
    const reason = `Capacity check ${Date.now()}`;
    const date = new Date(sprint.startDate);
    while ([0, 6].includes(date.getUTCDay())) date.setUTCDate(date.getUTCDate() + 1);
    const day = date.toISOString().slice(0, 10);

    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    const totalLeave = page.locator('.capacity-panel .leave-val');
    await expect(page.locator('.member-cap-card').first()).toBeVisible({ timeout: 15000 });
    const before = parseFloat(await totalLeave.innerText());

    await page.locator('.capacity-section .section-header button', { hasText: 'Book leave' }).click();
    await page.locator('#leaveStartDateInput').fill(day);
    await page.locator('#leaveEndDateInput').fill(day);
    await page.locator('#leaveReasonInput').fill(reason);
    await page.locator('app-book-leave-modal .btn-save').click();

    try {
      await expect.poll(async () => parseFloat(await totalLeave.innerText())).toBe(before + 1);
    } finally {
      const leaves = await (await page.request.get(`/api/leaves?check=${Date.now()}`)).json();
      await page.request.delete(`/api/leaves/${leaves.find((leave: { reason: string }) => leave.reason === reason).id}`);
    }
  });

  test('should enforce leave date range validation where end date cannot be earlier than start date', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('.capacity-section')).toBeVisible({ timeout: 15000 });

    const bookLeaveBtn = page.locator('.capacity-section .section-header button', { hasText: 'Book leave' });
    await expect(bookLeaveBtn).toBeVisible();
    await bookLeaveBtn.click();
    await expect(page.locator('#leaveMemberSelect')).toBeVisible();

    await page.locator('#leaveStartDateInput').fill('2026-10-20');
    await page.locator('#leaveEndDateInput').fill('2026-10-15');

    const alertBanner = page.locator('app-book-leave-modal .date-validation-alert');
    await expect(alertBanner).toBeVisible({ timeout: 5000 });
    await expect(alertBanner).toContainText('cannot be earlier than Start date');

    const saveBtn = page.locator('app-book-leave-modal .btn-save');
    await expect(saveBtn).toBeDisabled();

    await page.locator('#leaveEndDateInput').fill('2026-10-22');
    await expect(alertBanner).not.toBeVisible({ timeout: 5000 });
    await expect(saveBtn).toBeEnabled();

    await page.locator('app-book-leave-modal .close-btn').click();
    await expect(page.locator('#leaveMemberSelect')).not.toBeVisible({ timeout: 5000 });
  });

  test('should book leave with Comp Off category for specific squad member, verify table pill and confirm modal text', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('.capacity-section')).toBeVisible({ timeout: 15000 });

    const bookLeaveBtn = page.locator('.capacity-section .section-header button', { hasText: 'Book leave' });
    await expect(bookLeaveBtn).toBeVisible();
    await bookLeaveBtn.click();
    await expect(page.locator('#leaveMemberSelect')).toBeVisible();

    const memberSelect = page.locator('#leaveMemberSelect');
    const memberOptions = await memberSelect.locator('option').all();
    let selectedMemberName = '';
    if (memberOptions.length > 2) {
      const value = await memberOptions[2].getAttribute('value');
      const text = await memberOptions[2].textContent();
      selectedMemberName = text ? text.split('(')[0].trim() : '';
      if (value) await memberSelect.selectOption(value);
    } else if (memberOptions.length > 1) {
      const value = await memberOptions[1].getAttribute('value');
      const text = await memberOptions[1].textContent();
      selectedMemberName = text ? text.split('(')[0].trim() : '';
      if (value) await memberSelect.selectOption(value);
    }

    await page.locator('#leaveStartDateInput').fill('2026-11-02');
    await page.locator('#leaveEndDateInput').fill('2026-11-03');

    const compOffCard = page.locator('app-book-leave-modal .type-card', { hasText: 'Comp Off' });
    await expect(compOffCard).toBeVisible();
    await compOffCard.click();
    await expect(compOffCard).toHaveClass(/selected/);

    await page.locator('#leaveReasonInput').fill('Sprint weekend support comp off');

    const saveBtn = page.locator('app-book-leave-modal .btn-save');
    await expect(saveBtn).toBeEnabled();
    await saveBtn.click();
    await expect(page.locator('#leaveMemberSelect')).not.toBeVisible({ timeout: 5000 });

    await expect(page.locator('app-confirmation-popup .confirmation-popup-card', { hasText: 'Comp Off' })).toBeVisible({ timeout: 5000 });

    const compRow = page.locator('.leaves-table .leave-row', { hasText: 'Comp Off' }).first();
    await expect(compRow).toBeVisible({ timeout: 10000 });

    const pill = compRow.locator('.leave-type-pill');
    await expect(pill).toContainText('Comp Off');
    await expect(pill).not.toContainText('Privilege');

    if (selectedMemberName) {
      await expect(compRow).toContainText(selectedMemberName);
    }

    const deleteBtn = compRow.locator('.delete-btn');
    await expect(deleteBtn).toBeVisible();
    await deleteBtn.click();

    const confirmModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmModal).toBeVisible();
    await expect(confirmModal).toContainText('Comp Off');
    await expect(confirmModal).toContainText('Delete leave?');

    const confirmActionBtn = confirmModal.locator('.btn-confirm-action', { hasText: 'Delete leave?' });
    await expect(confirmActionBtn).toBeVisible();
    await confirmActionBtn.click();
    await expect(confirmModal).not.toBeVisible({ timeout: 5000 });
  });

  test('should edit an existing leave record, update reason and leave type, and verify updated table pill', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('.capacity-section')).toBeVisible({ timeout: 15000 });

    const timestamp = Date.now();
    const originalReason = `Initial Dental Checkup ${timestamp}`;
    const updatedReason = `Updated Specialist Treatment ${timestamp}`;

    const bookLeaveBtn = page.locator('.capacity-section .section-header button', { hasText: 'Book leave' });
    await expect(bookLeaveBtn).toBeVisible();
    await bookLeaveBtn.click();
    await expect(page.locator('#leaveMemberSelect')).toBeVisible();

    const memberSelect = page.locator('#leaveMemberSelect');
    const memberOptions = await memberSelect.locator('option').all();
    if (memberOptions.length > 1) {
      const value = await memberOptions[1].getAttribute('value');
      if (value) await memberSelect.selectOption(value);
    }

    const today = new Date().toISOString().split('T')[0];
    await page.locator('#leaveStartDateInput').fill(today);
    await page.locator('#leaveEndDateInput').fill(today);
    await page.locator('#leaveReasonInput').fill(originalReason);

    const saveBtn = page.locator('app-book-leave-modal .btn-save');
    await saveBtn.click();
    await expect(page.locator('#leaveMemberSelect')).not.toBeVisible({ timeout: 5000 });

    const leaveRow = page.locator('.leaves-table .leave-row', { hasText: originalReason });
    await expect(leaveRow).toBeVisible({ timeout: 10000 });

    const editBtn = leaveRow.locator('.edit-btn');
    await expect(editBtn).toBeVisible();
    await editBtn.click();

    const editModal = page.locator('app-book-leave-modal .modal-content');
    await expect(editModal).toBeVisible();
    await expect(editModal.locator('.modal-title')).toContainText('Edit leave');
    await expect(page.locator('#leaveReasonInput')).toHaveValue(originalReason);

    await page.locator('#leaveReasonInput').fill(updatedReason);

    const sickCard = editModal.locator('.type-card', { hasText: 'Sick Leave' });
    await expect(sickCard).toBeVisible();
    await sickCard.click();
    await expect(sickCard).toHaveClass(/selected/);

    const saveChangesBtn = editModal.locator('.btn-save', { hasText: 'Save Changes' });
    await expect(saveChangesBtn).toBeVisible();
    await saveChangesBtn.click();
    await expect(editModal).not.toBeVisible({ timeout: 5000 });

    const updatedRow = page.locator('.leaves-table .leave-row', { hasText: updatedReason });
    await expect(updatedRow).toBeVisible({ timeout: 10000 });
    await expect(updatedRow.locator('.leave-type-pill')).toContainText('Sick Leave');

    await updatedRow.locator('.delete-btn').click();
    const confirmModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmModal).toBeVisible();
    await confirmModal.locator('.btn-confirm-action', { hasText: 'Delete leave?' }).click();
    await expect(confirmModal).not.toBeVisible({ timeout: 5000 });
    await expect(page.locator('.leaves-table .leave-row', { hasText: updatedReason })).not.toBeVisible({ timeout: 10000 });
  });

  test('should delete leave record directly from within edit modal with cancel safeguard', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('.capacity-section')).toBeVisible({ timeout: 15000 });

    const timestamp = Date.now();
    const testReason = `Leave For Modal Delete Test ${timestamp}`;

    await page.locator('.capacity-section .section-header button', { hasText: 'Book leave' }).click();
    await expect(page.locator('#leaveMemberSelect')).toBeVisible();

    const memberSelect = page.locator('#leaveMemberSelect');
    const memberOptions = await memberSelect.locator('option').all();
    if (memberOptions.length > 1) {
      const value = await memberOptions[1].getAttribute('value');
      if (value) await memberSelect.selectOption(value);
    }

    const today = new Date().toISOString().split('T')[0];
    await page.locator('#leaveStartDateInput').fill(today);
    await page.locator('#leaveEndDateInput').fill(today);
    await page.locator('#leaveReasonInput').fill(testReason);
    await page.locator('app-book-leave-modal .btn-save').click();
    await expect(page.locator('#leaveMemberSelect')).not.toBeVisible({ timeout: 5000 });

    const leaveRow = page.locator('.leaves-table .leave-row', { hasText: testReason });
    await expect(leaveRow).toBeVisible({ timeout: 10000 });
    await leaveRow.locator('.edit-btn').click();

    const editModal = page.locator('app-book-leave-modal .modal-content');
    await expect(editModal).toBeVisible();

    const deleteInsideBtn = editModal.locator('.btn-danger', { hasText: 'Delete Leave' });
    await expect(deleteInsideBtn).toBeVisible();
    await deleteInsideBtn.click();

    const confirmModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmModal).toBeVisible();
    await expect(confirmModal).toContainText('Delete leave?');

    await confirmModal.locator('.btn-secondary').click();
    await expect(confirmModal).not.toBeVisible({ timeout: 5000 });
    await expect(page.locator('.leaves-table .leave-row', { hasText: testReason })).toBeVisible();

    await page.locator('.leaves-table .leave-row', { hasText: testReason }).locator('.delete-btn').click();
    await expect(confirmModal).toBeVisible();
    await confirmModal.locator('.btn-confirm-action', { hasText: 'Delete leave?' }).click();
    await expect(confirmModal).not.toBeVisible({ timeout: 5000 });
    await expect(page.locator('.leaves-table .leave-row', { hasText: testReason })).not.toBeVisible({ timeout: 10000 });
  });

  test('should record and display "Logged by: Developer" when Developer role logs a leave', async ({ page }) => {
    const roleSelect = page.locator('[data-testid="role-select"]');
    await expect(roleSelect).toBeVisible();
    await roleSelect.selectOption('Developer');
    await page.waitForTimeout(200);

    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('.capacity-section')).toBeVisible({ timeout: 15000 });

    const timestamp = Date.now();
    const devReason = `Dev Planned Leave ${timestamp}`;

    const bookBtn = page.locator('.capacity-section .section-header button', { hasText: 'Book leave' });
    await expect(bookBtn).toBeVisible();
    await bookBtn.click();

    await expect(page.locator('#leaveMemberSelect')).toBeVisible();

    const memberSelect = page.locator('#leaveMemberSelect');
    const memberOptions = await memberSelect.locator('option').all();
    if (memberOptions.length > 1) {
      const value = await memberOptions[1].getAttribute('value');
      if (value) await memberSelect.selectOption(value);
    }

    const today = new Date().toISOString().split('T')[0];
    await page.locator('#leaveStartDateInput').fill(today);
    await page.locator('#leaveEndDateInput').fill(today);
    await page.locator('#leaveReasonInput').fill(devReason);

    await page.locator('app-book-leave-modal .btn-save').click();
    await expect(page.locator('#leaveMemberSelect')).not.toBeVisible({ timeout: 5000 });

    const leaveRow = page.locator('.leaves-table .leave-row', { hasText: devReason });
    await expect(leaveRow).toBeVisible({ timeout: 10000 });
    await expect(leaveRow).toContainText('Logged by: Developer');
    await expect(leaveRow).not.toContainText('Logged by: Scrum Master');
  });

  test('should enforce mandatory reason field validation on leave booking and show meaningful success notification when booked', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
    await expect(page.locator('.capacity-section')).toBeVisible({ timeout: 15000 });

    const bookBtn = page.locator('.capacity-section .section-header button', { hasText: 'Book leave' });
    await expect(bookBtn).toBeVisible();
    await bookBtn.click();

    await expect(page.locator('#leaveMemberSelect')).toBeVisible();

    await page.locator('#leaveReasonInput').fill('');
    await page.locator('app-book-leave-modal .btn-save').click();

    const alertBanner = page.locator('app-book-leave-modal .validation-alert-banner');
    await expect(alertBanner).toBeVisible();
    await expect(alertBanner).toContainText('Reason is mandatory');

    const timestamp = Date.now();
    const validReason = `Annual Family Vacation ${timestamp}`;
    await page.locator('#leaveReasonInput').fill(validReason);
    await page.locator('app-book-leave-modal .btn-save').click();
    await expect(page.locator('#leaveMemberSelect')).not.toBeVisible({ timeout: 5000 });

    const toast = page.locator('.confirmation-popup-card .popup-message');
    await expect(toast).toBeVisible({ timeout: 5000 });
    await expect(toast).toContainText('was added');
  });
});
