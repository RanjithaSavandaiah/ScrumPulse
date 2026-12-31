import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

test.describe('Zero Console Errors & Warnings Sentinel', () => {
  test('nothing is asked for that a visitor who is not signed in may not have', async ({ page }) => {
    const problems: string[] = [];
    page.on('console', message => message.type() === 'error' && problems.push(message.text()));
    page.on('response', response => response.status() >= 400 && problems.push(`${response.status()} ${response.url()}`));
    const prompt = page.getByTestId('join-squad');

    await page.goto('/app');
    await expect(prompt).toBeVisible();
    await expect(page.locator('.tab-btn')).toHaveCount(0);
    await page.getByTitle('Refresh Data').click();
    await page.goto('/app/board-connection');
    await expect(prompt).toBeVisible();

    await prompt.getByRole('link', { name: 'Try the demo' }).click();
    await page.waitForURL('**/app');
    await expect(page.locator('.tab-btn').first()).toBeVisible();
    await page.getByRole('button', { name: 'Exit demo' }).click();
    await page.goto('/app');
    await expect(prompt).toBeVisible();
    await page.waitForLoadState('networkidle');

    expect(problems).toEqual([]);
  });

  test('a visitor joins from there, and the squad opens at once', async ({ page }) => {
    await page.goto('/app/board-connection');
    await page.getByTestId('join-squad').getByRole('button', { name: 'Enter join code' }).click();
    await page.locator('app-squad-modal').getByRole('button', { name: 'Cancel' }).click();
    await page.goto('/app');
    await page.getByTestId('join-squad').getByRole('button', { name: 'Enter join code' }).click();
    const dialog = page.locator('app-squad-modal');
    await dialog.getByLabel(/code/i).fill(DEMO_JOIN_CODE);
    await dialog.getByLabel(/name/i).fill('Visitor');
    await dialog.locator('.btn-primary').click();
    await expect(page.locator('.tab-btn').first()).toBeVisible();
    await expect(page.locator('#squadSelect')).not.toHaveValue('');
  });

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
