import { test, expect } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Pull Requests Analytics', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
    await page.getByRole('button', { name: /Pull Requests/i }).click();
    await expect(page.getByRole('heading', { name: 'Pull requests', exact: true })).toBeVisible({ timeout: 15000 });
  });

  test('should log a pull request review, verify KPIs and developer scorecard', async ({ page }) => {
    const timestamp = Date.now();
    const prNumber = `#PR-${timestamp.toString().slice(-4)}`;
    const prTitle = `Feature: Resilient Circuit Breaker & Webhooks ${timestamp}`;

    const kpiLocator = page.locator('.kpi-card:has-text("Pull requests") .kpi-val');
    const initialPrKpi = await kpiLocator.innerText();
    const initialPrCount = parseInt(initialPrKpi, 10) || 0;

    await page.getByRole('button', { name: /Log pull request/i }).click();
    await expect(page.locator('#prTitleInput')).toBeVisible();

    const authorSelect = page.locator('#prAuthorSelect');
    const authorOptions = await authorSelect.locator('option').all();
    if (authorOptions.length > 0) {
      const authorVal = await authorOptions[0].getAttribute('value');
      if (authorVal) {
        await authorSelect.selectOption(authorVal);
      }
    }

    const sprintModalSelect = page.locator('#prSprintModalSelect');
    const sprintOptions = await sprintModalSelect.locator('option').all();
    if (sprintOptions.length > 1) {
      await sprintModalSelect.selectOption({ index: 1 });
    }

    await page.locator('#prNumberInput').fill(prNumber);
    await page.locator('#prTitleInput').fill(prTitle);
    await page.locator('#prTotalCommentsInput').fill('8');
    await page.locator('#prActionableCommentsInput').fill('5');
    await page.locator('#prReviewSummaryTextarea').fill('Refactored polling loop, added timeout backoff, verified idempotency.');
    await page.locator('#prReviewStatusSelect').selectOption('Approved');

    await page.locator('.btn-save-pr').click();
    await expect(page.locator('#prTitleInput')).not.toBeVisible();

    const prRow = page.locator('.pr-table tr', { hasText: prTitle });
    await expect(prRow).toBeVisible({ timeout: 10000 });
    await expect(prRow).toContainText(prNumber);
    await expect(prRow).toContainText('5 actionable');

    await expect(kpiLocator).toHaveText(String(initialPrCount + 1), { timeout: 10000 });

    const sprintSelect = page.locator('#prSprintSelect');
    await sprintSelect.selectOption({ index: 1 });
    await expect(page.locator('.pr-metrics-section')).toBeVisible();

    await sprintSelect.selectOption('ALL');
    await expect(prRow).toBeVisible();

    await prRow.locator('.btn-delete-pr').click();
    await page.locator('app-confirm-modal').getByRole('button', { name: 'Delete Record' }).click();
    await expect(prRow).not.toBeVisible({ timeout: 5000 });
  });

  test('should display Azure DevOps sync button and handle sync invocation or connection error', async ({ page }) => {
    const syncBtn = page.locator('[data-testid="sync-pr-azure-btn"]');
    await expect(syncBtn).toBeVisible();

    await syncBtn.click();

    // The demo squad may or may not have a board.
    const banner = page.locator('[data-testid="pr-sync-error-banner"], [data-testid="pr-sync-success-banner"]');
    await expect(banner).toBeVisible({ timeout: 15000 });

    if (await page.locator('[data-testid="pr-sync-error-banner"]').isVisible()) {
      const configLink = page.locator('[data-testid="configure-board-link"]');
      await expect(configLink).toBeVisible();
      await expect(configLink).toHaveAttribute('href', '/app/board-connection');
    }
  });

  test('should open PR CSV import modal, accept file upload, and import PR records', async ({ page }) => {
    const importBtn = page.locator('[data-testid="import-pr-csv-btn"]');
    await expect(importBtn).toBeVisible();
    await importBtn.click();

    const fileInput = page.locator('[data-testid="pr-csv-file-input"]');
    await expect(fileInput).toBeAttached();

    const confirmBtn = page.locator('[data-testid="confirm-import-pr-csv-btn"]');
    await expect(confirmBtn).toBeDisabled();

    const sampleCsv =
      `"PR Number","Title","Author","Sprint","Total Comments","Actionable Comments","Status","URL"\n` +
      `"#9901","Refactor GraphQL schema generator","Oscar","Sprint 1","10","4","Merged","https://dev.azure.com/org/proj/_git/repo/pullrequest/9901"\n`;

    await fileInput.setInputFiles({
      name: 'test-prs.csv',
      mimeType: 'text/csv',
      buffer: Buffer.from(sampleCsv, 'utf-8')
    });

    await expect(confirmBtn).toBeEnabled();

    const importPromise = page.waitForResponse(
      (response) => response.url().includes('/api/pullrequests/import') || response.url().includes('/api/pull-requests/import')
    );
    await confirmBtn.click();
    await importPromise;

    await expect(fileInput).not.toBeVisible();
    await expect(page.locator('[data-testid="pr-sync-success-banner"]')).toBeVisible({ timeout: 10000 });
  });
});

