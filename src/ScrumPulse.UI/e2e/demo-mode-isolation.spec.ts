import { test, expect } from './test';

test.describe('Live Demo vs Real Dashboard Isolation & Theory Pages Edge Cases', () => {
  test('Edge Case 1: Live Demo -> Return to Home -> Hero Launch Dashboard button exits demo mode', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });
    await expect(demoBanner).toContainText('Sample data for a fictional squad');

    await page.goto('/', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-landing')).toBeVisible();

    await expect(demoBanner).toHaveCount(0);

    const heroLaunchBtn = page.locator('.hero-actions a', { hasText: 'Open the app' }).first();
    await heroLaunchBtn.click();
    await page.waitForURL('**/app');

    await expect(demoBanner).toHaveCount(0);
    await expect(page.locator('app-dashboard')).toBeVisible();
  });

  test('Edge Case 2: Live Demo -> Return to Home -> Bottom CTA Launch Dashboard button exits demo mode', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });

    await page.goto('/', { waitUntil: 'domcontentloaded' });
    await expect(demoBanner).toHaveCount(0);

    const ctaLaunchBtn = page.locator('.marketing-page > .hero-actions a', { hasText: 'Open the app' }).last();
    await ctaLaunchBtn.click();
    await page.waitForURL('**/app');

    await expect(demoBanner).toHaveCount(0);
    await expect(page.locator('app-dashboard')).toBeVisible();
  });

  test('Edge Case 3: Live Demo -> Visit Theory/Blog -> Navigation Header Launch Dashboard exits demo mode', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });

    await page.goto('/blog', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-blog-list')).toBeVisible();
    await expect(demoBanner).toHaveCount(0);

    const navLaunchBtn = page.locator('.marketing-header .btn-launch');
    await navLaunchBtn.click();
    await page.waitForURL('**/app');

    await expect(demoBanner).toHaveCount(0);
    await expect(page.locator('app-dashboard')).toBeVisible();
  });

  test('Edge Case 4: Exit Demo button from yellow banner returns to home and clears demo mode', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });

    await page.locator('.demo-exit').click();
    await page.waitForURL('**/');

    await expect(page.locator('app-landing')).toBeVisible();
    await expect(demoBanner).toHaveCount(0);

    await page.locator('.marketing-header .btn-launch').click();
    await page.waitForURL('**/app');

    await expect(demoBanner).toHaveCount(0);
  });

  test('Edge Case 5: In-session browser reload on /app preserves demo mode while inside the workspace', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });

    await page.reload({ waitUntil: 'domcontentloaded' });

    await expect(demoBanner).toBeVisible({ timeout: 10000 });
    await expect(demoBanner).toContainText('Sample data for a fictional squad');
  });

  test('Edge Case 6: Neither Voice-to-Text bar nor Demo Banner are displayed on theory and marketing routes', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const captureBar = '.voice-bar';
    const demoBanner = '.demo-banner';

    await expect(page.locator(captureBar)).toBeVisible();
    await expect(page.locator(demoBanner)).toBeVisible();

    const publicRoutes = ['/', '/blog', '/about', '/contact', '/privacy-policy', '/terms'];
    for (const route of publicRoutes) {
      await page.goto(route, { waitUntil: 'domcontentloaded' });
      await expect(page.locator(captureBar), `Voice bar should be hidden on ${route}`).toHaveCount(0);
      await expect(page.locator(demoBanner), `Demo banner should be hidden on ${route}`).toHaveCount(0);
    }
  });

  test('Edge Case 7: Clean visitor directly navigating to /app does NOT show demo banner and is in real workspace', async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-dashboard')).toBeVisible();

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toHaveCount(0);
  });

  test('Edge Case 8: Demo mode banner persists across workspace sub-routes (/app -> /app/board-connection)', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });

    await page.goto('/app/board-connection', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-board-connection')).toBeVisible();

    await expect(demoBanner).toBeVisible();
    await expect(demoBanner).toContainText('Sample data for a fictional squad');
  });

  test('Edge Case 9: User in real mode on /app who navigates to /demo switches cleanly into demo mode', async ({ page }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-dashboard')).toBeVisible();
    await expect(page.locator('.demo-banner')).toHaveCount(0);

    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });
    await expect(demoBanner).toContainText('Sample data for a fictional squad');
  });

  test('Edge Case 10: Temporary visit to /about from demo mode preserves demo mode when browser back is used', async ({ page }) => {
    await page.goto('/demo', { waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    const demoBanner = page.locator('.demo-banner');
    await expect(demoBanner).toBeVisible({ timeout: 10000 });

    await page.goto('/about', { waitUntil: 'domcontentloaded' });
    await expect(page.locator('app-about')).toBeVisible();
    await expect(demoBanner).toHaveCount(0);

    await page.goBack({ waitUntil: 'domcontentloaded' });
    await page.waitForURL('**/app');

    await expect(demoBanner).toBeVisible({ timeout: 10000 });
    await expect(demoBanner).toContainText('Sample data for a fictional squad');
  });
});
