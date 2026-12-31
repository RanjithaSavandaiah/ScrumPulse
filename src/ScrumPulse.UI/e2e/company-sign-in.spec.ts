import { test, expect } from './test';

test('nobody sees company accounts while they are not set up', async ({ page }) => {
  await page.goto('/app', { waitUntil: 'domcontentloaded' });
  await expect(page.getByTestId('join-squad')).toBeVisible();
  await expect(page.getByRole('link', { name: /^Sign in with/ })).toHaveCount(0);
  expect((await page.request.get('/api/auth/sso', { maxRedirects: 0 })).status()).toBe(404);
});

test('with company accounts, one button leads to the sign-in page, and a problem is explained', async ({ page }) => {
  await page.route('**/api/auth/session', route => route.fulfill({ json: { isAuthenticated: false, role: 'Developer', companySignInName: 'Avengers account' } }));
  await page.route('**/api/auth/sso', route => route.fulfill({ status: 302, headers: { location: '/app?signIn=not-on-roster' } }));

  await page.goto('/app', { waitUntil: 'domcontentloaded' });
  await page.getByRole('link', { name: 'Sign in with your Avengers account' }).click();

  await expect(page.getByRole('alert')).toContainText('no squad has your work email on its roster');
  await expect(page.getByRole('button', { name: 'Enter join code' })).toBeVisible();
});
