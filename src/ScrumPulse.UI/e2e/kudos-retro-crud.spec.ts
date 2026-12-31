import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';
import { unlockScrumMaster } from './helpers';

test.describe('Kudos Wall & Retrospective Interactive Lifecycle', () => {
  test.beforeEach(async ({ page }) => {
    await page.request.post('/api/auth/join', {
      data: { joinCode: DEMO_JOIN_CODE, displayName: 'Scrum Master' }
    });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
  });

  test('should publish peer kudos card with explicit badge, sender, receiver, and trigger reaction counters', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Kudos' }).click();
    await expect(page.locator('.kudos-section')).toBeVisible({ timeout: 15000 });

    const timestamp = Date.now();
    const kudosMessage = `Exceptional test automation and code coverage work! ${timestamp}`;

    const giveKudosBtn = page.locator('.kudos-section .section-header button', { hasText: 'Give Kudos' });
    await expect(giveKudosBtn).toBeVisible();
    await giveKudosBtn.click();

    await expect(page.locator('#kudosMessageTextarea')).toBeVisible();

    const senderSelect = page.locator('#kudosSenderSelect');
    const senderOptions = await senderSelect.locator('option').all();
    let senderName = '';
    if (senderOptions.length > 1) {
      const senderVal = await senderOptions[1].getAttribute('value');
      const text = await senderOptions[1].textContent();
      senderName = text ? text.split('(')[0].trim() : '';
      if (senderVal) await senderSelect.selectOption(senderVal);
    }

    const receiverSelect = page.locator('#kudosReceiverSelect');
    const receiverOptions = await receiverSelect.locator('option').all();
    let receiverName = '';
    if (receiverOptions.length > 2) {
      const receiverVal = await receiverOptions[2].getAttribute('value');
      const text = await receiverOptions[2].textContent();
      receiverName = text ? text.split('(')[0].trim() : '';
      if (receiverVal) await receiverSelect.selectOption(receiverVal);
    } else if (receiverOptions.length > 1) {
      const receiverVal = await receiverOptions[1].getAttribute('value');
      const text = await receiverOptions[1].textContent();
      receiverName = text ? text.split('(')[0].trim() : '';
      if (receiverVal) await receiverSelect.selectOption(receiverVal);
    }

    const badgeCard = page.locator('app-give-kudos-modal .badge-card', { hasText: 'Innovation Star' });
    if (await badgeCard.isVisible()) {
      await badgeCard.click();
      await expect(badgeCard).toHaveClass(/selected/);
    }

    await page.locator('#kudosMessageTextarea').fill(kudosMessage);

    const publishBtn = page.locator('app-give-kudos-modal .btn-save');
    await expect(publishBtn).toBeEnabled();
    await publishBtn.click();
    await expect(page.locator('#kudosMessageTextarea')).not.toBeVisible({ timeout: 5000 });

    const card = page.locator('.kudos-card', { hasText: kudosMessage });
    await expect(card).toBeVisible({ timeout: 10000 });

    await expect(card.locator('.kudos-badge')).toContainText('Innovation Star');
    await expect(card.locator('.kudos-message')).toHaveText(kudosMessage);
    if (senderName) {
      await expect(card.locator('.kudos-author')).toContainText(senderName);
    }
    if (receiverName) {
      await expect(card.locator('.kudos-author')).toContainText(receiverName);
    }

    const reactionBtn = card.locator('.reaction-btn').first();
    await expect(reactionBtn).toBeVisible();
    await reactionBtn.click();
    await expect(reactionBtn).toHaveClass(/active-reaction/);
  });

  test('should add retro card in specific category column, upvote, manage action items, and delete retro card', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Retrospective' }).click();
    await expect(page.locator('.retro-section')).toBeVisible({ timeout: 15000 });

    const timestamp = Date.now();
    const retroContent = `Pipeline deployment stalls due to Azure VM agent restart ${timestamp}`;
    const actionTitle = `Automate performance monitoring ${timestamp}`;

    const addCardBtn = page.locator('.retro-section .header-right-actions button', { hasText: 'Add Retro Card' });
    await expect(addCardBtn).toBeVisible();
    await addCardBtn.click();

    await expect(page.locator('#retroContentTextarea')).toBeVisible();

    const didntGoWellCard = page.locator('app-add-retro-card-modal .category-card', { hasText: "Didn't Go Well" });
    if (await didntGoWellCard.isVisible()) {
      await didntGoWellCard.click();
      await expect(didntGoWellCard).toHaveClass(/selected/);
    }

    await page.locator('#retroAnonymousCheckbox').check();
    await page.locator('#retroContentTextarea').fill(retroContent);

    await page.locator('app-add-retro-card-modal .btn-save').click();
    await expect(page.locator('#retroContentTextarea')).not.toBeVisible({ timeout: 5000 });

    const columnPanel = page.locator('.column-panel', { hasText: "What Didn't Go Well" });
    await expect(columnPanel).toBeVisible({ timeout: 10000 });

    const card = columnPanel.locator('.retro-card', { hasText: retroContent });
    await expect(card).toBeVisible({ timeout: 10000 });

    const voteBtn = card.locator('.btn-vote');
    await expect(voteBtn).toBeVisible();
    await voteBtn.click();

    const addActionBtn = page.locator('.column-header-row .btn-mini-add');
    await expect(addActionBtn).toBeVisible();
    await addActionBtn.click();

    await expect(page.locator('#retroActionTitleInput')).toBeVisible();
    await page.locator('#retroActionTitleInput').fill(actionTitle);
    await page.locator('.modal-footer .btn-save', { hasText: 'Add action item' }).click();
    await expect(page.locator('#retroActionTitleInput')).not.toBeVisible({ timeout: 5000 });

    const actionCard = page.locator('.action-item-card', { hasText: actionTitle });
    await expect(actionCard).toBeVisible({ timeout: 10000 });

    const checkbox = actionCard.locator('input[type="checkbox"]');
    await expect(checkbox).toBeVisible();
    await checkbox.check();

    const deleteActionBtn = actionCard.locator('.icon-action-btn.delete-action');
    await expect(deleteActionBtn).toBeVisible();
    await deleteActionBtn.click();

    const confirmActionModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmActionModal).toBeVisible();
    await expect(confirmActionModal).toContainText('Delete Action Item');

    await confirmActionModal.locator('.btn-secondary').click();
    await expect(confirmActionModal).not.toBeVisible({ timeout: 5000 });
    await expect(actionCard).toBeVisible();

    await deleteActionBtn.click();
    await expect(confirmActionModal).toBeVisible();
    const confirmDeleteActionBtn = confirmActionModal.locator('.btn-confirm-action', { hasText: 'Delete Action Item' });
    await expect(confirmDeleteActionBtn).toBeVisible();
    await confirmDeleteActionBtn.click();
    await expect(confirmActionModal).not.toBeVisible({ timeout: 5000 });
    await expect(page.locator('.action-item-card', { hasText: actionTitle })).not.toBeVisible({ timeout: 10000 });

    const deleteBtn = card.locator('.delete-action');
    await expect(deleteBtn).toBeVisible();
    await deleteBtn.click();

    const confirmCardModal = page.locator('app-confirm-modal .modal-box');
    await expect(confirmCardModal).toBeVisible();
    await expect(confirmCardModal).toContainText('Delete Note');

    await confirmCardModal.locator('.btn-secondary').click();
    await expect(confirmCardModal).not.toBeVisible({ timeout: 5000 });
    await expect(card).toBeVisible();

    await deleteBtn.click();
    await expect(confirmCardModal).toBeVisible();
    const confirmBtn = confirmCardModal.locator('.btn-confirm-action', { hasText: 'Delete Note' });
    await expect(confirmBtn).toBeVisible();
    await confirmBtn.click();
    await expect(confirmCardModal).not.toBeVisible({ timeout: 5000 });

    await expect(page.locator('.retro-card', { hasText: retroContent })).not.toBeVisible({ timeout: 10000 });
  });
});
