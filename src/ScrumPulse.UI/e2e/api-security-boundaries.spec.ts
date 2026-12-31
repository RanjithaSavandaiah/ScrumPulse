import { expect, test } from './test';
import { DEMO_JOIN_CODE } from './demo-squad';

/** Uses requests instead of a page, because attackers do not use the UI. */

const SQUAD_DATA_ENDPOINTS = [
  '/api/standups',
  '/api/workitems',
  '/api/blockers',
  '/api/teammembers',
  '/api/monthlyfeedback'
];

test.describe('API security boundaries', () => {
  test('squad data requires a session', async ({ request }) => {
    for (const endpoint of SQUAD_DATA_ENDPOINTS) {
      const response = await request.get(endpoint);

      expect(
        [401, 403],
        `${endpoint} must not serve squad data without a session`
      ).toContain(response.status());
    }
  });

  test('1:1 feedback stays private, even just after a Scrum Master has loaded it', async ({ playwright, baseURL }) => {
    const scrumMaster = await playwright.request.newContext({ baseURL });
    const developer = await playwright.request.newContext({ baseURL });
    const join = { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Boundary Test' } };

    await scrumMaster.post('/api/auth/join', join);
    expect((await scrumMaster.post('/api/auth/verify-pin', { data: { pin: '1234' } })).ok()).toBeTruthy();
    await developer.post('/api/auth/join', join);

    const members = await (await scrumMaster.get('/api/teammembers')).json();
    const saved = await scrumMaster.post('/api/feedback', {
      data: { teamMemberId: members[0].id, monthYear: '2026-08', scrumMasterFeedback: 'Private note', happinessIndex: 2, smRating: 3 }
    });
    const feedbackId = (await saved.json()).id;
    const individualInsight = `/api/aicoach/individual/${members[0].id}`;

    try {
      // The Scrum Master goes first, so each response is already in the output cache.
      for (const endpoint of ['/api/feedback', '/api/monthlyfeedback', individualInsight]) {
        expect((await scrumMaster.get(endpoint)).status(), endpoint).toBe(200);
        expect((await developer.get(endpoint)).status(), endpoint).toBe(403);
      }

      expect(await (await scrumMaster.get('/api/executivereports/export-json')).text()).toContain('Private note');
      expect(await (await developer.get('/api/executivereports/export-json')).text()).not.toContain('Private note');

      const update = await developer.put(`/api/feedback/${feedbackId}`, { data: { teamMemberId: members[0].id } });
      expect(update.status()).toBe(403);
    } finally {
      await scrumMaster.delete(`/api/feedback/${feedbackId}`);
      await scrumMaster.dispose();
      await developer.dispose();
    }
  });

  test('a forged X-Team-Id header grants nothing', async ({ request }) => {
    const response = await request.get('/api/standups', {
      headers: { 'X-Team-Id': '00000000-0000-0000-0000-000000000001' }
    });

    expect([401, 403]).toContain(response.status());
  });

  test('a forged X-User-Role header does not grant Scrum Master', async ({ request }) => {
    const response = await request.delete('/api/workitems/00000000-0000-0000-0000-000000000001', {
      headers: { 'X-User-Role': 'ScrumMaster' }
    });

    expect([401, 403]).toContain(response.status());
  });

  test('the PIN alone cannot reach a squad without a session', async ({ request }) => {
    const response = await request.post('/api/auth/verify-pin', {
      data: { pin: '1234' },
      headers: { 'X-Team-Id': '00000000-0000-0000-0000-000000000001' }
    });

    expect(response.status(), 'Elevation must require an existing squad session').toBe(401);
  });

  test('a browser User-Agent does not substitute for a session', async ({ request }) => {
    const response = await request.post('/api/auth/verify-pin', {
      data: { pin: '1234' },
      headers: {
        'User-Agent': 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)',
        'sec-ch-ua': '"Chromium";v="120"'
      }
    });

    expect(response.status()).toBe(401);
  });

  test('an unknown join code is rejected', async ({ request }) => {
    const response = await request.post('/api/auth/join', {
      data: { joinCode: 'NOT-A-REAL-CODE', displayName: 'Mallory' }
    });

    expect(response.status()).toBe(401);
  });

  test('squads are not listed to somebody without a session', async ({ request }) => {
    expect(await (await request.get('/api/teams')).json()).toEqual([]);
  });

  test('a request larger than the app needs is refused', async ({ request }) => {
    await request.post('/api/auth/join', { data: { joinCode: DEMO_JOIN_CODE, displayName: 'Anna' } });

    // The server may close the connection before the whole request has been sent.
    const outcome = await request.post('/api/retrospectives/cards', { data: { category: 'WentWell', content: 'x'.repeat(2_000_000) } })
      .then(response => response.status(), () => 'closed');

    expect([413, 'closed']).toContain(outcome);
  });

  test('the join endpoint validates its input', async ({ request }) => {
    const response = await request.post('/api/auth/join', {
      data: { joinCode: '', displayName: '' }
    });

    expect(response.status()).toBe(400);
  });

  test('session state is reported honestly to an anonymous caller', async ({ request }) => {
    const response = await request.get('/api/auth/session');

    expect(response.ok()).toBeTruthy();
    expect((await response.json()).isAuthenticated).toBe(false);
  });

  test('any issued session cookie cannot be read by script', async ({ request }) => {
    const response = await request.post('/api/auth/join', {
      data: { joinCode: 'NOT-A-REAL-CODE', displayName: 'Mallory' }
    });

    const setCookie = response.headers()['set-cookie'];

    if (setCookie) {
      expect(setCookie.toLowerCase()).toContain('httponly');
      expect(setCookie.toLowerCase()).toContain('samesite=strict');
    }
  });

  test('repeated PIN attempts are rate limited', async ({ request }) => {
    // A four digit PIN is only ten thousand combinations; without a limit it falls quickly.
    const statuses: number[] = [];

    for (let attempt = 0; attempt < 12; attempt++) {
      const response = await request.post('/api/auth/verify-pin', { data: { pin: '0000' } });
      statuses.push(response.status());
    }

    expect(
      statuses.some((status) => status === 429),
      'Expected the auth rate limiter to reject a burst of PIN attempts'
    ).toBeTruthy();

    await new Promise((resolve) => setTimeout(resolve, 2500));
  });
});
