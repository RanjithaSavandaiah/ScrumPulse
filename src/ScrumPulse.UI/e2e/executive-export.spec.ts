import { readFileSync } from 'node:fs';
import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

test.describe('Executive Suite Multi-Duration Export & AI Synthesis', () => {
  test.beforeEach(async ({ page }) => {
    await page.request.post('/api/auth/join', {
      data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' }
    });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await page.locator('.tab-btn', { hasText: 'Reports' }).click();
    await expect(page.locator('.hero-title')).toBeVisible({ timeout: 10000 });
  });

  test('should display multi-duration time horizon filters', async ({ page }) => {
    await expect(page.locator('.scope-pill', { hasText: 'By Sprint' })).toBeVisible();
    await expect(page.locator('.scope-pill', { hasText: 'By Month' })).toBeVisible();
    await expect(page.locator('.scope-pill', { hasText: 'By Quarter' })).toBeVisible();
    await expect(page.locator('.scope-pill', { hasText: 'Custom dates' })).toBeVisible();
    await expect(page.locator('.scope-pill', { hasText: 'All Time' })).toBeVisible();

    await expect(page.locator('.btn-excel')).toBeVisible();
    await expect(page.locator('.btn-pdf')).toBeVisible();
  });

  test('should filter by custom duration and update preview KPIs', async ({ page }) => {
    await page.locator('.scope-pill', { hasText: 'Custom dates' }).click();
    const dateInput = page.locator('.date-select').first();
    await expect(dateInput).toBeVisible();

    await page.locator('.mini-preset', { hasText: '14d' }).click();

    await expect(page.locator('.metrics-grid')).toBeVisible();
  });

  test('should show 360 AI Intelligence with Strengths and Weakness Findings', async ({ page }) => {
    const aiPanel = page.locator('.ai-executive-panel');
    await expect(aiPanel).toBeVisible({ timeout: 10000 });
    await expect(aiPanel.locator('.ai-findings-list')).toBeVisible();
    await expect(aiPanel.locator('.ai-recs-list')).toBeVisible();
  });

  test('should download reports in every format, with real content', async ({ page }) => {
    for (const [name, extension, signature] of [
      ['Export Excel', '.xlsx', 'PK'],
      ['Export PDF', '.pdf', '%PDF'],
      ['Export CSV', '.csv', '']
    ]) {
      const [download] = await Promise.all([
        page.waitForEvent('download'),
        page.getByRole('button', { name }).click()
      ]);
      const content = readFileSync(await download.path());

      expect(download.suggestedFilename()).toContain(extension);
      expect(content.length).toBeGreaterThan(50);
      expect(content.toString('latin1').startsWith(signature)).toBeTruthy();
    }
  });
});
