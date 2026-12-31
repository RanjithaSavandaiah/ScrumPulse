import { test, expect } from './test';

test.describe('Public pages', () => {
  // The real script would load ads from the network, and its content is not ours to test.
  test.beforeEach(({ page }) => page.route(/googlesyndication\.com/, route => route.fulfill({ contentType: 'text/javascript', body: '' })));

  const pages = [
    { path: '/', heading: 'See where your sprint is actually losing time' },
    { path: '/about', heading: 'About ScrumPulse' },
    { path: '/contact', heading: 'Contact' },
    { path: '/blog', heading: 'Delivery notes' },
    { path: '/tools', heading: 'Free calculators for Scrum teams' },
    { path: '/tools/sprint-forecast', heading: 'Sprint forecast calculator' },
    { path: '/tools/sprint-capacity', heading: 'Sprint capacity calculator' },
    { path: '/tools/cycle-time-percentiles', heading: 'Cycle time percentile calculator' },
    { path: '/glossary', heading: 'Scrum and delivery glossary' },
    { path: '/privacy-policy', heading: 'Privacy policy' },
    { path: '/terms', heading: 'Terms of use' }
  ];

  for (const { path, heading } of pages) {
    test(`${path} opens without signing in and has its own title and description`, async ({ page }) => {
      const errors: string[] = [];
      page.on('pageerror', error => errors.push(error.message));

      await page.goto(path, { waitUntil: 'domcontentloaded' });

      await expect(page.getByRole('heading', { level: 1 })).toHaveText(heading);
      await expect(page).toHaveTitle(/ScrumPulse/);
      await expect(page.locator('meta[name="description"]')).toHaveAttribute('content', /\w{3,}/);
      expect(errors).toEqual([]);
    });

    test(`${path} is readable before any script runs`, async ({ request }) => {
      const html = await (await request.get(path)).text();

      expect(html).toContain('<h1');
      expect(html).toContain(heading.split(' ')[0]);
    });
  }

  test('an article opens from the list and links back to it', async ({ page }) => {
    await page.goto('/blog', { waitUntil: 'domcontentloaded' });
    const first = page.locator('.post-card').first();
    const title = await first.locator('h3').innerText();

    await first.click();

    await expect(page).toHaveURL(/\/blog\/.+/);
    await expect(page.getByRole('heading', { level: 1 })).toHaveText(title);
    await expect(page.locator('.article-body')).not.toBeEmpty();

    await page.locator('.back-link').click();
    await expect(page).toHaveURL(/\/blog$/);
  });

  for (const [from, to] of [
    ['/privacy', /\/privacy-policy$/],
    ['/terms-of-service', /\/terms$/],
    ['/dashboard', /\/app$/]
  ] as const) {
    test(`${from} leads somewhere useful`, async ({ page }) => {
      await page.goto(from, { waitUntil: 'domcontentloaded' });

      await expect(page).toHaveURL(to);
    });
  }

  test('an address that does not exist says so, with status 404', async ({ page }) => {
    for (const path of ['/no/such/page', '/blog/no-such-article']) {
      const response = await page.goto(path, { waitUntil: 'domcontentloaded' });

      expect(response!.status()).toBe(404);
      await expect(page.getByRole('heading', { level: 1 })).toHaveText('This page does not exist');
      await expect(page.getByRole('link', { name: 'All articles' })).toBeVisible();
    }
  });

  test('every page in the sitemap exists, names itself as the original and is in the sitemap once', async ({ request }) => {
    const sitemap = await (await request.get('/sitemap.xml')).text();
    const addresses = Array.from(sitemap.matchAll(/<loc>([^<]+)<\/loc>/g), match => match[1]);
    expect(addresses.length).toBeGreaterThan(30);
    expect(new Set(addresses).size).toBe(addresses.length);
    expect(sitemap).not.toContain('/app');

    const titles = new Set<string>();
    for (const address of addresses) {
      const response = await request.get(new URL(address).pathname);
      const html = await response.text();
      expect(response.status(), address).toBe(200);
      expect(html, address).toContain(`rel="canonical" href="${address}"`);
      expect(html, address).toContain('content="index, follow');
      titles.add(/<title>([^<]+)/.exec(html)![1]);
    }
    expect(titles.size).toBe(addresses.length);

    expect(await (await request.get('/robots.txt')).text()).toContain('Sitemap: https://');
  });

  test('Google can recognise the site, and ads code is only on pages with content', async ({ request }) => {
    const publisher = /pub-\d+/.exec(await (await request.get('/ads.txt')).text())![0];
    const html = async (path: string) => (await request.get(path)).text();

    for (const path of ['/', '/blog', '/blog/why-busy-teams-are-slow', '/tools/sprint-forecast', '/glossary']) {
      expect(await html(path), path).toContain(`adsbygoogle.js?client=ca-${publisher}`);
    }
    for (const path of ['/contact', '/privacy-policy', '/terms', '/no-such-page', '/app', '/demo', '/app/board-connection']) {
      expect(await html(path), path).not.toContain('adsbygoogle.js');
    }
    expect(await html('/')).toContain(`name="google-adsense-account" content="ca-${publisher}"`);
  });

  test('no advertising script comes along into the app', async ({ page }) => {
    const thirdParties: string[] = [];
    await page.goto('/blog', { waitUntil: 'load' });
    await expect(page.locator('script[src*="adsbygoogle"]')).toHaveCount(1);
    page.on('request', request => {
      const host = new URL(request.url()).hostname;
      if (!/localhost|127\.0\.0\.1|fonts\.(googleapis|gstatic)\.com/.test(host) && request.url().startsWith('http')) thirdParties.push(request.url());
    });

    await page.locator('.btn-launch').click();
    await expect(page.locator('app-dashboard')).toBeVisible();

    await expect(page.locator('script[src*="adsbygoogle"]')).toHaveCount(0);
    expect(thirdParties).toEqual([]);
  });

  test('a calculator answers while you type', async ({ page }) => {
    await page.goto('/tools/sprint-forecast', { waitUntil: 'load' });
    await expect(page.getByTestId('likely')).toHaveText('7 Sprints');

    await page.getByTestId('history').fill('10, 10, 10');
    await page.getByTestId('items').fill('30');

    await expect(page.getByTestId('likely')).toHaveText('3 Sprints');
  });

  test('the contents of an article lead to its sections, and pages fit a phone', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 700 });
    for (const path of ['/', '/blog', '/blog/cycle-time-from-azure-devops', '/blog/dora-metrics-for-scrum-teams', '/tools/sprint-capacity', '/glossary']) {
      await page.goto(path, { waitUntil: 'load' });
      expect(await page.evaluate(() => document.documentElement.scrollWidth), path).toBeLessThanOrEqual(375);
    }

    await page.goto('/blog/why-busy-teams-are-slow', { waitUntil: 'load' });
    await page.locator('.article-contents a').last().click();
    await expect(page).toHaveURL(/\/blog\/why-busy-teams-are-slow#what-the-formula-does-not-say$/);
    await expect(page.locator('#what-the-formula-does-not-say')).toBeInViewport();
  });

  test('contact details are real links', async ({ page }) => {
    await page.goto('/contact', { waitUntil: 'domcontentloaded' });

    await expect(page.locator('a[href^="mailto:"]').first()).toBeVisible();
    await expect(page.locator('.contact-card a[href^="https://github.com/"]')).toHaveAttribute('rel', /noopener/);
  });
});
