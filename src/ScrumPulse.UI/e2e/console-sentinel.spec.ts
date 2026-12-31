import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

test.describe('Zero Console Errors & Warnings Sentinel', () => {
  test('should load entire application and all feature tabs with zero console errors or warnings', async ({ page }) => {
    const consoleIssues: string[] = [];

    page.on('console', message => {
      const type = message.type();
      const text = message.text();
      if (type === 'error' || type === 'warning') {
        // Ads cannot load in CI.
        if (text.includes('googlesyndication') || text.includes('adsbygoogle') || text.includes('AdBannerComponent')) return;
        consoleIssues.push(`[${type.toUpperCase()}] ${text}`);
      }
    });

    page.on('pageerror', error => {
      consoleIssues.push(`[PAGE ERROR] ${error.name}: ${error.message}\n${error.stack}`);
    });

    await page.goto('/', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-landing')).toBeVisible({ timeout: 15000 });

    await page.request.post('/api/auth/join', {
      data: { joinCode: DEMO_JOIN_CODE, displayName: 'Developer' }
    });
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-dashboard')).toBeVisible({ timeout: 15000 });

    const tabs = [
      'Work Items',
      'Daily Standup',
      'Git PRs',
      'Team Roster',
      'Blockers',
      'Tech Hub',
      'Kudos',
      '1on1 Reviews',
      'Executive Report',
      'AI Coach'
    ];

    for (const tabName of tabs) {
      const tabBtn = page.locator('.tab-btn', { hasText: tabName }).first();
      if (await tabBtn.isVisible()) {
        await tabBtn.click();
        await page.waitForTimeout(300);
      }
    }

    for (const route of ['/about', '/contact', '/blog', '/privacy-policy', '/terms']) {
      await page.goto(route, { waitUntil: 'domcontentloaded' });
      await page.waitForTimeout(200);
    }

    expect(consoleIssues, `Detected console errors/warnings during execution:\n${consoleIssues.join('\n')}`).toEqual([]);
  });
});
