import { test, expect } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Daily Standup Feed, CRUD & Co-Located Timer', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Daily Standup' }).click();
    await expect(page.locator('.standup-section')).toBeVisible({ timeout: 15000 });
  });

  test('should log, edit, and delete a daily standup update', async ({ page }) => {
    const timestamp = Date.now();
    const yesterdaySummary = `Shipped core validation tests ${timestamp}`;
    const todayPlan = `Executing E2E test matrix ${timestamp}`;

    const logBtn = page.locator('app-standup-feed .btn-primary', { hasText: 'Log My Standup' });
    await expect(logBtn).toBeVisible();
    await logBtn.click();

    await expect(page.locator('#standupYesterdaySummary')).toBeVisible();

    const memberSelect = page.locator('#standupMemberSelect');
    await expect(memberSelect).toBeVisible();
    const options = await memberSelect.locator('option').all();
    if (options.length > 1) {
      const firstVal = await options[1].getAttribute('value');
      if (firstVal) {
        await memberSelect.selectOption(firstVal);
      }
    }

    const energyCard = page.locator('.energy-card').first();
    if (await energyCard.isVisible()) {
      await energyCard.click();
    }

    await page.locator('#standupYesterdaySummary').fill(yesterdaySummary);
    await page.locator('#standupTodayPlan').fill(todayPlan);
    await page.locator('#standupBlockersText').fill('None');

    await page.locator('app-log-standup-modal .btn-save').click();
    await expect(page.locator('#standupYesterdaySummary')).not.toBeVisible({ timeout: 5000 });

    const card = page.locator('.standup-item', { hasText: yesterdaySummary });
    await expect(card).toBeVisible({ timeout: 10000 });
    await expect(card).toContainText(todayPlan);

    const editBtn = card.locator('.edit-btn');
    await expect(editBtn).toBeVisible();
    await editBtn.click();

    await expect(page.locator('#standupTodayPlan')).toBeVisible();
    const updatedPlan = `${todayPlan} - VERIFIED`;
    await page.locator('#standupTodayPlan').fill(updatedPlan);
    await page.locator('app-log-standup-modal .btn-save').click();
    await expect(page.locator('#standupTodayPlan')).not.toBeVisible({ timeout: 5000 });

    await expect(card).toContainText(updatedPlan);

    const deleteBtn = card.locator('.delete-btn');
    await expect(deleteBtn).toBeVisible();
    await deleteBtn.click();

    const confirmModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmModal).toBeVisible();
    await expect(confirmModal).toContainText('Delete standup?');

    await confirmModal.locator('.btn-secondary').click();
    await expect(confirmModal).not.toBeVisible({ timeout: 5000 });
    await expect(card).toBeVisible();

    await deleteBtn.click();
    await expect(confirmModal).toBeVisible();
    const confirmBtn = page.locator('.btn-confirm-action', { hasText: 'Delete Update' });
    await expect(confirmBtn).toBeVisible();
    await confirmBtn.click();
    await expect(confirmBtn).not.toBeVisible({ timeout: 5000 });

    await expect(page.locator('.standup-item', { hasText: yesterdaySummary })).not.toBeVisible({ timeout: 10000 });
  });

  test('should control co-located standup timer (start, pause, reset, next, select speaker)', async ({ page }) => {
    const timerCard = page.locator('.timer-card');
    await expect(timerCard).toBeVisible();

    const timerBtn = timerCard.locator('.btn-timer-main');
    await expect(timerBtn).toBeVisible();

    await timerBtn.click();
    await expect(timerBtn).toContainText('Pause');
    await expect(timerCard.locator('.timer-circle')).toHaveClass(/running/);

    await timerBtn.click();
    await expect(timerBtn).toContainText('Start');

    const resetBtn = timerCard.locator('.btn-reset');
    await expect(resetBtn).toBeVisible();
    await resetBtn.click();
    await expect(timerCard.locator('.timer-digits')).toContainText('2:00');

    const nextBtn = timerCard.locator('.btn-next');
    await expect(nextBtn).toBeVisible();
    await nextBtn.click();

    const queueItems = timerCard.locator('.queue-item');
    const queueCount = await queueItems.count();
    if (queueCount > 1) {
      await queueItems.nth(1).click();
      await expect(queueItems.nth(1)).toHaveClass(/active-speaker/);
    }
  });

  test('should enforce mandatory field validation on standup modal and display meaningful success notification when logged', async ({ page }) => {
    const logBtn = page.locator('app-standup-feed .btn-primary', { hasText: 'Log My Standup' });
    await expect(logBtn).toBeVisible();
    await logBtn.click();

    await expect(page.locator('#standupYesterdaySummary')).toBeVisible();

    const memberSelect = page.locator('#standupMemberSelect');
    await expect(memberSelect).toBeVisible();
    const options = await memberSelect.locator('option').all();
    if (options.length > 1) {
      const firstVal = await options[1].getAttribute('value');
      if (firstVal) {
        await memberSelect.selectOption(firstVal);
      }
    }

    await page.locator('#standupYesterdaySummary').fill('');
    await page.locator('#standupTodayPlan').fill('Some plan');
    await page.locator('app-log-standup-modal .btn-save').click();

    const alertBanner = page.locator('app-log-standup-modal .validation-alert-banner');
    await expect(alertBanner).toBeVisible();
    await expect(alertBanner).toContainText("Yesterday's accomplishments is mandatory");

    const timestamp = Date.now();
    const yesterday = `Completed refactor ${timestamp}`;
    await page.locator('#standupYesterdaySummary').fill(yesterday);
    await page.locator('#standupTodayPlan').fill('');
    await page.locator('app-log-standup-modal .btn-save').click();
    await expect(alertBanner).toContainText("Today's commitment is mandatory");

    const today = `Verify automated tests ${timestamp}`;
    await page.locator('#standupTodayPlan').fill(today);
    await page.locator('app-log-standup-modal .btn-save').click();
    await expect(page.locator('#standupYesterdaySummary')).not.toBeVisible({ timeout: 5000 });

    const successToast = page.locator('.confirmation-popup-card .popup-message');
    await expect(successToast).toBeVisible({ timeout: 5000 });
    await expect(successToast).toContainText('was added');
  });
});
