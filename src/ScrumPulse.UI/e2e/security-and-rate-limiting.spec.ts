import { test, expect } from './test';
import { createSquad, openTab } from './helpers';

test.describe('Security Hardening & Rate Limiting Verification', () => {
  test('should enforce OWASP security headers and suppress server fingerprints', async ({ request }) => {
    const response = await request.get('/healthz');
    expect(response.ok()).toBeTruthy();

    const headers = response.headers();

    expect(headers['x-content-type-options']).toBe('nosniff');
    expect(headers['x-frame-options']).toBe('DENY');
    expect(headers['x-xss-protection']).toBe('0');
    expect(headers['referrer-policy']).toBe('strict-origin-when-cross-origin');
    expect(headers['content-security-policy']).toBeDefined();
    expect(headers['content-security-policy']).toContain("default-src 'self'");
    expect(headers['permissions-policy']).toBeDefined();
    expect(headers['permissions-policy']).toContain('camera=()');

    expect(headers['x-powered-by']).toBeUndefined();
    if (headers['server']) {
      expect(headers['server'].toLowerCase()).not.toContain('kestrel');
    }
  });

  test('should enforce rate limiting on auth endpoints with HTTP 429 after limit exceeded', async ({ request }) => {
    // The test partition allows 3 requests, so the other tests keep theirs.
    const responses = await Promise.all(
      Array.from({ length: 6 }, () =>
        request.post('/api/auth/verify-pin', {
          data: { pin: '0000' },
          headers: {
            'Content-Type': 'application/json',
            'X-Test-Rate-Limit': 'true'
          }
        })
      )
    );

    const statuses = responses.map(response => response.status());
    const has429 = statuses.includes(429);
    expect(has429).toBeTruthy();
  });

  test('should not disclose raw SQL or internal exception traces on error', async ({ request }) => {
    const response = await request.get('/api/workitems/invalid-guid-value');
    const body = await response.text();

    expect(body.toLowerCase()).not.toContain('microsoft.entityframeworkcore');
    expect(body.toLowerCase()).not.toContain('sqliteexception');
    expect(body.toLowerCase()).not.toContain('sqlcommand');
    expect(body.toLowerCase()).not.toContain('connectionstring');
    expect(body.toLowerCase()).not.toContain('stack trace');
  });
});

test.describe('Cross-site scripting', () => {
  test.use({ mayBeRefused: true });

  test('text that looks like HTML is shown as text, everywhere it appears', async ({ page }) => {
    const attack = '<img src=x onerror="window.wasAttacked = true"><script>window.wasAttacked = true</script>';
    const { api, members, sprint } = await createSquad(page);
    await api('post', '/api/workitems', { title: attack, description: attack, type: 'TaskPbi', priority: 'High', storyPoints: 1, assigneeId: members[0].id, sprintId: sprint.id });
    await api('post', '/api/kudos', { senderId: members[1].id, receiverId: members[0].id, badge: 'TeamPlayer', message: attack });

    for (const tab of ['Overview', 'Work Items', 'Kudos']) {
      await openTab(page, tab);
      await expect(page.locator('main')).toContainText('<img src=x');
    }
    expect(await page.evaluate(() => 'wasAttacked' in window)).toBe(false);
  });

  for (const path of ['/', '/about', '/blog', '/app', '/app/board-connection']) {
    test(`a script that gets into ${path} does not run`, async ({ page }) => {
      await page.goto(path);
      await page.evaluate(() => {
        const script = document.createElement('div');
        try {
          script.innerHTML = '<img src="/x" onerror="window.wasAttacked = true">';
        } catch {
          // Trusted types refuse it before the policy has to.
        }
        document.body.append(script);
        const link = document.createElement('a');
        link.href = 'javascript:window.wasAttacked = true';
        link.click();
      });
      await page.waitForLoadState('networkidle');

      expect(await page.evaluate(() => 'wasAttacked' in window)).toBe(false);
    });
  }

  test('the browser does not turn text into HTML inside the application', async ({ page }) => {
    await page.goto('/app');

    expect(await page.evaluate(() => {
      try {
        document.createElement('div').innerHTML = '<b>text</b>';
        return 'accepted';
      } catch (refused) {
        return (refused as Error).name;
      }
    })).toBe('TypeError');
  });
});
