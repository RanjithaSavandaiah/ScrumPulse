import { test, expect } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';
import { createSquad, unlockScrumMaster } from './helpers';

test.describe('Personal sign-in for 1:1 reviews', () => {
  test('a new visitor can join through the UI and see only their own reviews', async ({ page, browser, baseURL }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);

    const members = await (await page.request.get('/api/teammembers')).json();
    const [mine, colleague] = members;
    const feedbackIds: string[] = [];

    for (const [member, note] of [[mine, 'Note meant for me'], [colleague, 'Note meant for my colleague']]) {
      const saved = await page.request.post('/api/feedback', {
        data: { teamMemberId: member.id, monthYear: '2026-07', scrumMasterFeedback: note, happinessIndex: 4, smRating: 4 }
      });
      feedbackIds.push((await saved.json()).id);
    }

    const visitorContext = await browser.newContext({ baseURL });

    try {
      await page.locator('.tab-btn', { hasText: 'Team Roster' }).click();
      const card = page.locator('.member-card', { hasText: mine.name.replace(/\s*\([^)]*\)/g, '') }).first();
      await card.locator('[data-testid="issue-sign-in-code"]').click();
      const code = (await card.locator('[data-testid="sign-in-code"]').innerText()).trim();

      // A separate browser with no session at all, joining the way a real person does.
      const visitor = await visitorContext.newPage();
      await visitor.goto('/app', { waitUntil: 'domcontentloaded' });
      await visitor.locator('[data-testid="squad-select"]').selectOption('__join__');
      await visitor.locator('#joinCodeInputField').fill(DEMO_JOIN_CODE);
      await visitor.locator('#joinNameInputField').fill('New Visitor');
      await visitor.locator('.modal-actions button', { hasText: 'Join Squad' }).click();
      await expect(visitor.locator('.modal-card')).toHaveCount(0);

      await visitor.locator('.tab-btn', { hasText: 'My 1:1 Reviews' }).click();
      const myReviews = visitor.locator('app-my-reviews');
      await expect(myReviews.locator('#memberSignInCode')).toBeVisible();
      expect((await visitor.request.get('/api/my/feedback')).status()).toBe(403);

      await myReviews.locator('#memberSignInCode').fill('WRONG-CODE');
      await myReviews.locator('button', { hasText: 'Sign in' }).click();
      await expect(myReviews.getByRole('alert')).toContainText('does not match anyone');

      await myReviews.locator('#memberSignInCode').fill(code);
      await myReviews.locator('button', { hasText: 'Sign in' }).click();
      await expect(myReviews).toContainText('Note meant for me');
      await expect(myReviews).not.toContainText('Note meant for my colleague');
      expect((await visitor.request.get('/api/feedback')).status()).toBe(403);

      await visitor.reload({ waitUntil: 'domcontentloaded' });
      await visitor.locator('.tab-btn', { hasText: 'My 1:1 Reviews' }).click();
      await expect(myReviews).toContainText('Note meant for me');

      await myReviews.locator('[data-testid="member-sign-out"]').click();
      await expect(myReviews.locator('#memberSignInCode')).toBeVisible();
      await expect(myReviews).not.toContainText('Note meant for me');
    } finally {
      for (const id of feedbackIds) {
        await page.request.delete(`/api/feedback/${id}`);
      }
      await visitorContext.close();
    }
  });

  test('a Scrum Master can replace a join code that has leaked', async ({ page, playwright, baseURL }) => {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);

    // A squad of its own, so the shared demo squad keeps the code the other tests rely on.
    const created = await page.request.post('/api/teams', { data: { name: `Rotation ${Date.now()}` } });
    const squad = await created.json();
    const outsider = await playwright.request.newContext({ baseURL });
    const joinWith = (joinCode: string) =>
      outsider.post('/api/auth/join', { data: { joinCode, displayName: 'Outsider' } });

    try {
      expect((await joinWith(squad.joinCode)).status()).toBe(200);
      expect((await outsider.post(`/api/teams/${squad.id}/join-code`)).status()).toBe(403);

      await page.reload({ waitUntil: 'domcontentloaded' });
      await unlockScrumMaster(page);
      await page.locator('[data-testid="squad-select"]').selectOption(squad.id);
      await page.locator('.tab-btn', { hasText: 'Team Roster' }).click();
      const shownCode = page.locator('[data-testid="squad-join-code"]');
      await expect(shownCode).toHaveText(squad.joinCode);

      await page.locator('[data-testid="change-join-code"]').click();
      await page.locator('app-confirm-modal button', { hasText: 'Change Code' }).click();
      await expect(shownCode).not.toHaveText(squad.joinCode);

      expect((await joinWith(squad.joinCode)).status()).toBe(401);
      expect((await joinWith((await shownCode.innerText()).trim())).status()).toBe(200);
    } finally {
      await outsider.dispose();
    }
  });

  test('join codes are not published to people outside the squad', async ({ page, request }) => {
    const squad = await createSquad(page);
    await request.post('/api/auth/join', { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Outsider' } });

    const teams: { id: string; joinCode: string }[] = await (await request.get('/api/teams')).json();

    expect(teams.find(team => team.id === squad.id)?.joinCode).toBe('');
  });
});
