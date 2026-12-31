import { test, expect } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Advanced Workflows, Validations & Edge Cases', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
  });

  test('should enforce work item validation boundary and advance through complete 6-stage lifecycle', async ({ page }) => {
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Work Items' }).click();
    await expect(page.locator('.work-items-section')).toBeVisible({ timeout: 15000 });

    const addBtn = page.locator('.section-header button', { hasText: 'Add work item' });
    await expect(addBtn).toBeVisible();
    await addBtn.click();

    const modalContent = page.locator('app-add-work-item-modal .modal-content');
    await expect(modalContent).toBeVisible();

    const saveBtn = modalContent.locator('.modal-footer .btn-save');
    const titleInput = page.locator('#workItemTitleInput');

    await saveBtn.click();
    const alertBanner = modalContent.locator('.validation-alert-banner');
    await expect(alertBanner).toBeVisible();
    await expect(alertBanner).toContainText('Work item title is mandatory');

    await titleInput.fill('    ');
    await saveBtn.click();
    await expect(alertBanner).toBeVisible();
    await expect(alertBanner).toContainText('Work item title is mandatory');

    const timestamp = Date.now();
    const itemTitle = `E2E Full Pipeline Story ${timestamp}`;
    await titleInput.fill(itemTitle);
    await page.locator('#workItemDescTextarea').fill('End-to-end full 6-stage lifecycle validation.');
    await expect(saveBtn).toBeEnabled();

    await page.locator('#workItemDoRTextarea').fill('Given full pipeline scenario, When verified end-to-end, Then all 6 stages pass.');

    await page.locator('.points-selector .point-btn', { hasText: '5' }).click();
    await saveBtn.click();
    await expect(modalContent).not.toBeVisible({ timeout: 5000 });

    const itemCard = page.locator('.work-item-card', { hasText: itemTitle });
    await expect(itemCard).toBeVisible({ timeout: 10000 });
    await expect(itemCard.locator('.status-badge')).toContainText(/Backlog/i);

    const pickUpBtn = itemCard.locator('button', { hasText: 'Pick up' });
    await expect(pickUpBtn).toBeVisible();
    await pickUpBtn.click();
    await expect(itemCard.locator('.status-badge')).toContainText(/InProgress|In Progress/i, { timeout: 10000 });

    const createPrBtn = itemCard.locator('button', { hasText: 'Create PR' });
    await expect(createPrBtn).toBeVisible();
    await createPrBtn.click();
    await page.locator('#prUrlInput').fill('https://github.com/fikacoders/shop/pull/42');
    await expect(page.locator('#prNumberInput')).toHaveValue('#42');
    await page.getByRole('button', { name: 'Save and continue' }).click();
    await expect(itemCard.locator('.status-badge')).toContainText(/PR Created|PrCreated/i, { timeout: 10000 });

    const approvePrBtn = itemCard.locator('button', { hasText: 'Approve PR' });
    await expect(approvePrBtn).toBeVisible();
    await approvePrBtn.click();
    await expect(itemCard.locator('.status-badge')).toContainText(/PR Approved|PrApproved/i, { timeout: 10000 });

    const mergeBtn = itemCard.locator('button', { hasText: 'Merge to Master' });
    await expect(mergeBtn).toBeVisible();
    await mergeBtn.click();
    await expect(itemCard.locator('.status-badge')).toContainText(/Merged/i, { timeout: 10000 });

    const startQaBtn = itemCard.locator('button', { hasText: 'Start QA' });
    await expect(startQaBtn).toBeVisible();
    await startQaBtn.click();
    await expect(itemCard.locator('.status-badge')).toContainText(/QA|InQa/i, { timeout: 10000 });

    const markDoneBtn = itemCard.locator('button', { hasText: 'Mark Done' });
    await expect(markDoneBtn).toBeVisible();
    await markDoneBtn.click();
    await expect(itemCard.locator('.status-badge')).toContainText(/Done/i, { timeout: 10000 });

    await itemCard.locator('button.btn-edit').click();
    await expect(modalContent).toBeVisible();
    await modalContent.locator('.modal-footer .btn-danger', { hasText: 'Delete Story' }).click();

    const confirmDeleteModal = page.locator('app-add-work-item-modal app-confirm-modal .modal-box');
    await expect(confirmDeleteModal).toBeVisible();
    await confirmDeleteModal.locator('button.btn-confirm-action', { hasText: 'Delete Story' }).click();

    await expect(modalContent).not.toBeVisible({ timeout: 5000 });
    await expect(page.locator('.work-item-card', { hasText: itemTitle })).not.toBeVisible({ timeout: 10000 });
  });

  test('should enforce blocker SLA resolution safeguards with notes', async ({ page }) => {
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Blocker' }).click();
    await expect(page.locator('.blockers-section')).toBeVisible({ timeout: 15000 });

    const timestamp = Date.now();
    const blockerTitle = `E2E 4h SLA Gateway Timeout ${timestamp}`;

    const logBtn = page.locator('.blockers-section .section-header button', { hasText: 'Log Blocker' });
    await logBtn.click();

    await expect(page.locator('#blockerSummaryInput')).toBeVisible();
    await page.locator('#blockerSummaryInput').fill(blockerTitle);
    await page.locator('#blockerContextTextarea').fill('Upstream payment gateway timeout exceeding 4h SLA threshold.');

    const slaChip = page.locator('.sla-chip', { hasText: '4h' });
    if (await slaChip.isVisible()) {
      await slaChip.click();
    }

    await page.locator('app-add-blocker-modal .btn-save').click();
    await expect(page.locator('#blockerSummaryInput')).not.toBeVisible({ timeout: 5000 });

    const card = page.locator('app-blocker-card', { hasText: blockerTitle });
    await expect(card).toBeVisible({ timeout: 10000 });

    const resolveBtn = card.locator('.btn-resolve');
    await resolveBtn.click();

    const resolveModal = page.locator('app-resolve-blocker-modal .modal-content');
    await expect(resolveModal).toBeVisible();

    await resolveModal.locator('button', { hasText: 'Cancel' }).click();
    await expect(resolveModal).not.toBeVisible({ timeout: 5000 });

    await expect(card.locator('.status-badge')).not.toContainText('Resolved');

    await resolveBtn.click();
    await expect(resolveModal).toBeVisible();
    await page.locator('#resolutionNotesTextarea').fill('Fallback redundant gateway activated and verified.');
    await resolveModal.locator('.btn-confirm').click();
    await expect(resolveModal).not.toBeVisible({ timeout: 5000 });

    await expect(card.locator('.status-badge')).toContainText('Resolved');

    await card.locator('.delete-btn').click();
    const confirmBtn = page.locator('.btn-confirm-action', { hasText: 'Delete Blocker' });
    await confirmBtn.click();
    await expect(page.locator('app-blocker-card', { hasText: blockerTitle })).not.toBeVisible({ timeout: 10000 });
  });

  test('should handle standup clock state transitions: start, pause, reset, and speaker cycling', async ({ page }) => {
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Daily Standup' }).click();
    await expect(page.locator('.standup-section')).toBeVisible({ timeout: 15000 });

    const timerCard = page.locator('.timer-card');
    await expect(timerCard).toBeVisible();

    const timerBtn = timerCard.locator('.btn-timer-main');
    await expect(timerBtn).toBeVisible();

    await expect(timerBtn).toContainText('Start');

    await timerBtn.click();
    await expect(timerBtn).toContainText('Pause');
    await expect(timerCard.locator('.timer-circle')).toHaveClass(/running/);

    await timerBtn.click();
    await expect(timerBtn).toContainText('Start');

    const resetBtn = timerCard.locator('.btn-reset');
    await resetBtn.click();
    await expect(timerCard.locator('.timer-digits')).toContainText('2:00');

    const nextBtn = timerCard.locator('.btn-next');
    await nextBtn.click();

    const queueItems = timerCard.locator('.queue-item');
    const count = await queueItems.count();
    if (count > 0) {
      await queueItems.first().click();
      await expect(queueItems.first()).toBeVisible();
    }
  });
});
