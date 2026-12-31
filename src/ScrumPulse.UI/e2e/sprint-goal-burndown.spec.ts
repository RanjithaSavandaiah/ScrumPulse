import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

test.describe('Sprint Goal, Auto-Capacity & Burndown Radar', () => {
  test.beforeEach(async ({ page }) => {
    await page.request.post('/api/auth/join', {
      data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' }
    });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
  });

  test('should display Sprint Goal banner with velocity and leave-adjusted capacity', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Work Items' }).click();

    const goalBanner = page.locator('.sprint-goal-banner');
    await expect(goalBanner).toBeVisible({ timeout: 10000 });

    await expect(goalBanner.locator('.goal-text')).toBeVisible();
    await expect(goalBanner.locator('.metric-pill').first()).toBeVisible();
    await expect(goalBanner).toContainText('Net Capacity');
  });

  test('should render dynamic Burndown Graph and toggle view', async ({ page }) => {
    await page.locator('.tab-btn', { hasText: 'Work Items' }).click();

    const burndownCard = page.locator('app-sprint-burndown-chart');
    await expect(burndownCard).toBeVisible({ timeout: 10000 });

    const svgChart = burndownCard.locator('.burndown-svg');
    await expect(svgChart).toBeVisible();

    await expect(burndownCard.locator('.pace-pill')).toBeVisible();

    const toggleBtn = page.locator('.btn-burndown-toggle');
    await toggleBtn.click();
    await expect(burndownCard).not.toBeVisible();

    await toggleBtn.click();
    await expect(burndownCard).toBeVisible();
  });
});
