import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

test.describe('Team performance', () => {
  test.beforeEach(async ({ page }) => {
    await page.request.post('/api/auth/join', {
      data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' }
    });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await page.locator('.tab-btn', { hasText: 'Team Performance' }).click();
    await expect(page.locator('.performance-section')).toBeVisible({ timeout: 15000 });
  });

  test('shows the grade and can be refreshed', async ({ page }) => {
    await expect(page.locator('.loading-state')).not.toBeVisible({ timeout: 15000 });

    const heroCard = page.locator('.hero-grade-card');
    const noDataCard = page.locator('.no-data-card');

    const hasData = await heroCard.isVisible();

    if (hasData) {
      const gradeBadge = heroCard.locator('.grade-badge');
      await expect(gradeBadge).toBeVisible();
      const gradeLetter = await gradeBadge.locator('.grade-letter').textContent();
      expect(gradeLetter?.trim().length).toBeGreaterThan(0);

      const metricCards = page.locator('.metrics-grid .metric-card');
      const count = await metricCards.count();
      expect(count).toBeGreaterThan(0);

      const firstMetric = metricCards.first();
      await expect(firstMetric.locator('.metric-name')).toBeVisible();
      await expect(firstMetric.locator('.metric-value')).toBeVisible();

      const engagementCard = page.locator('.engagement-card');
      await expect(engagementCard).toBeVisible();
      await expect(engagementCard.locator('.engagement-metrics-row')).toBeVisible();

      const refreshBtn = heroCard.locator('.btn-refresh');
      await expect(refreshBtn).toBeVisible();
      await refreshBtn.click();
      await expect(page.locator('.loading-state')).not.toBeVisible({ timeout: 10000 });
      await expect(heroCard).toBeVisible();
    } else {
      await expect(noDataCard).toBeVisible();
      await expect(noDataCard.locator('.no-data-steps .step-card')).toHaveCount(3);

      const refreshBtn = noDataCard.locator('.btn-refresh-data');
      await expect(refreshBtn).toBeVisible();
      await refreshBtn.click();
      await expect(page.locator('.loading-state')).not.toBeVisible({ timeout: 10000 });

      const gotoLifecycleLink = noDataCard.locator('.btn-goto-lifecycle');
      await expect(gotoLifecycleLink).toBeVisible();
    }
  });
});
