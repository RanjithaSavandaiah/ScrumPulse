import { test, expect, Page } from './test';
import { Squad, createSquad, openTab, toast } from './helpers';

test.describe('Working with more than one squad', () => {
  test('a new squad can be used straight away, and the old one stays as it was', async ({ page }) => {
    const first = await createSquad(page);
    await openTab(page, 'Team Roster');
    const members = page.locator('app-team-roster .member-name');
    await expect(members).toHaveText(['Anna Berg', 'Bob Lund']);

    await page.locator('.btn-squad-action').click();
    const name = `Rockets ${Date.now()}`;
    await page.locator('#newSquadNameInput').fill(name);
    await page.locator('#newSquadDescInput').fill('Payments');
    await page.locator('.modal-card').getByRole('button', { name: 'Create Squad', exact: true }).click();
    await expect(page.locator('.modal-card')).toHaveCount(0);
    await expect(page.locator('#squadSelect option:checked')).toHaveText(name);
    await expect(members).toHaveCount(0);

    await page.locator('.team-roster-section .section-header').getByRole('button', { name: 'Add Team Member' }).click();
    await page.locator('.role-card', { hasText: 'QA Engineer' }).click();
    await page.locator('#newMemberNameInput').fill('Carla Dahl');
    await page.locator('.modal-content .btn-save').click();
    await expect(members).toHaveText(['Carla Dahl']);
    await expect(page.locator('.member-card')).toContainText('QA Engineer');

    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(page.locator('#squadSelect option:checked')).toHaveText(name);
    await page.locator('.tab-btn', { hasText: 'Team Roster' }).click();
    await expect(members).toHaveText(['Carla Dahl']);

    await page.locator('#squadSelect').selectOption(first.id);
    await expect(members).toHaveText(['Anna Berg', 'Bob Lund']);
    expect((await first.api('get', '/api/auth/session')).teamId).toBe(first.id);
  });

  test('a developer needs the join code of another squad', async ({ page, browser, baseURL }) => {
    const other = await createSquad(page);
    const own = await createSquad(page);
    const context = await browser.newContext({ baseURL });
    try {
      const visitor = await context.newPage();
      await visitor.request.post('/api/auth/join', { data: { joinCode: own.joinCode, displayName: 'Dev' } });
      await openTab(visitor, 'Team Roster', 'developer');
      await expect(visitor.locator('#squadSelect')).toHaveValue(own.id);

      await visitor.locator('#squadSelect').selectOption(other.id);
      const dialog = visitor.locator('.modal-card');
      await expect(dialog.locator('.error-banner')).toContainText(`Enter the join code of ${other.name}`);
      await expect(visitor.locator('#squadSelect')).toHaveValue(own.id);
      await dialog.getByRole('button', { name: 'Cancel' }).click();
      await expect(dialog).toHaveCount(0);

      await visitor.reload({ waitUntil: 'domcontentloaded' });
      await expect(visitor.locator('#squadSelect')).toHaveValue(own.id);
      await expect(dialog).toHaveCount(0);

      await visitor.locator('#squadSelect').selectOption(other.id);
      await visitor.locator('#joinCodeInputField').fill(other.joinCode.toLowerCase());
      await visitor.locator('#joinNameInputField').fill('Dev');
      await dialog.getByRole('button', { name: 'Join Squad' }).click();
      await expect(visitor.locator('#squadSelect')).toHaveValue(other.id);
    } finally {
      await context.close();
    }
  });

  test('the squad dialog can be left in every way, and copies the invite code', async ({ page, context }) => {
    await context.grantPermissions(['clipboard-read', 'clipboard-write']);
    const squad = await createSquad(page);
    await openTab(page, 'Team Roster');
    const dialog = page.locator('.modal-card');
    const open = () => page.locator('.btn-squad-action').click();

    await open();
    await dialog.getByTitle('Click to copy invite code').click();
    await expect(dialog.locator('.copied-indicator')).toBeVisible();
    expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(squad.joinCode);
    await dialog.getByRole('button', { name: 'Join with Code' }).click();
    await expect(page.locator('#joinCodeInputField')).toBeVisible();
    await dialog.getByRole('button', { name: 'Create New Squad' }).click();
    await expect(page.locator('#newSquadNameInput')).toBeVisible();
    await dialog.getByRole('button', { name: 'Cancel' }).click();
    await expect(dialog).toHaveCount(0);

    await open();
    await dialog.locator('h3').click();
    await expect(dialog).toBeVisible();
    await page.locator('.modal-overlay').click({ position: { x: 5, y: 5 } });
    await expect(dialog).toHaveCount(0);
  });

  test('losing Scrum Master access while creating a squad explains itself', async ({ page }) => {
    await createSquad(page);
    await openTab(page, 'Team Roster');
    await page.locator('.btn-squad-action').click();

    // The dialog covers the button, so this is what a second tab or a script would do.
    await page.locator('.btn-sm-locked').evaluate((button: HTMLElement) => button.click());

    const dialog = page.locator('.modal-card');
    await expect(dialog.locator('.error-banner')).toHaveText('Only authenticated Scrum Masters can create new squads.');
    await dialog.getByRole('button', { name: 'Close' }).click();
    await expect(dialog).toHaveCount(0);
  });
});

test.describe('Team roster', () => {
  let squad: Squad;
  const card = (page: Page, name: string) => page.locator('.member-card', { hasText: name });

  test.beforeEach(async ({ page }) => {
    squad = await createSquad(page);
  });

  test('a person can leave the squad, be found again and come back', async ({ page }) => {
    await openTab(page, 'Team Roster');
    const linkFrom = page.locator('#linkTalentSelect');

    await card(page, 'Bob Lund').getByTitle('Change squad assignment').selectOption('');
    await expect(card(page, 'Bob Lund')).toHaveCount(0);
    await linkFrom.selectOption(squad.members[1].id);
    await expect(card(page, 'Bob Lund')).toBeVisible();

    await card(page, 'Bob Lund').getByTitle('Change squad assignment').selectOption('');
    await expect(card(page, 'Bob Lund')).toHaveCount(0);
    await page.locator('.link-member-action').getByRole('button', { name: /Link All/ }).click();
    await expect(card(page, 'Bob Lund')).toBeVisible();
  });

  test('an empty squad offers the people without one, or a new person', async ({ page }) => {
    for (const member of squad.members) await squad.api('put', `/api/teammembers/${member.id}/squad`, { teamId: null });
    await openTab(page, 'Team Roster');
    const empty = page.locator('.empty-roster');
    await expect(empty).toContainText('people without a squad');

    await empty.getByRole('button', { name: 'Add New Member' }).click();
    await page.locator('.modal-content').getByRole('button', { name: 'Cancel' }).click();
    await empty.getByRole('button', { name: 'Add New Member' }).click();
    await page.locator('.modal-content .close-btn').click();
    await expect(page.locator('.modal-content')).toHaveCount(0);

    await empty.getByRole('button', { name: /Link All/ }).click();
    await expect(card(page, 'Anna Berg')).toBeVisible();
    await expect(card(page, 'Bob Lund')).toBeVisible();
  });

  test('in the directory of everyone, a person can be linked with one click', async ({ page }) => {
    await squad.api('put', `/api/teammembers/${squad.members[1].id}/squad`, { teamId: null });
    await openTab(page, 'Team Roster');
    await page.locator('#squadSelect').selectOption('');
    await expect(page.locator('.active-squad-title')).toHaveText('Everyone');
    await expect(card(page, 'Bob Lund')).toContainText('No squad');

    await card(page, 'Bob Lund').getByTitle('Change squad assignment').selectOption(squad.id);
    await expect(card(page, 'Bob Lund')).toContainText(squad.name);
  });

  test('codes, gates and removal ask first and can be called off', async ({ page }) => {
    await openTab(page, 'Team Roster');
    const confirm = page.locator('app-confirm-modal');

    await card(page, 'Anna Berg').getByTestId('issue-sign-in-code').click();
    await expect(page.getByTestId('sign-in-code')).toHaveText(/^\S{4}(-\S{4}){3}$/);
    await card(page, 'Anna Berg').getByRole('button', { name: 'Done' }).click();
    await expect(page.getByTestId('sign-in-code')).toHaveCount(0);

    await page.getByRole('button', { name: 'Quality gates' }).click();
    const gates = page.locator('app-configure-gates-modal');
    await gates.getByRole('button', { name: 'Cancel' }).click();
    await expect(gates).toHaveCount(0);

    await page.getByTestId('change-join-code').click();
    await confirm.getByRole('button', { name: 'Keep Current Code' }).click();
    await expect(page.getByTestId('squad-join-code')).toHaveText(squad.joinCode);

    for (const callOff of [
      () => confirm.getByRole('button', { name: 'Keep in Squad' }).click(),
      () => confirm.getByTitle('Close').click(),
      () => confirm.locator('.modal-backdrop').click({ position: { x: 5, y: 5 } })
    ]) {
      await card(page, 'Bob Lund').getByTitle('Remove from squad').click();
      await confirm.locator('.main-message').click();
      await callOff();
      await expect(confirm).toHaveCount(0);
    }
    await card(page, 'Bob Lund').getByTitle('Remove from squad').click();
    await confirm.locator('.btn-confirm-action').click();
    await expect(card(page, 'Bob Lund')).toHaveCount(0);
    await toast(page).last().getByRole('button', { name: 'Dismiss' }).click();
    await expect(toast(page)).toHaveCount(0);
  });
});

test.describe('Scrum Master PIN and the top bar', () => {
  const pin = (page: Page) => page.locator('.pin-modal-box');
  const key = (page: Page, name: string) => pin(page).locator('.key-btn', { hasText: name });
  const digits = (page: Page) => pin(page).locator('.pin-slot');
  const ask = (page: Page) => page.locator('#roleSelect').selectOption('ScrumMaster');

  test.beforeEach(async ({ page }) => {
    await createSquad(page);
    await openTab(page, 'Daily Standup', 'developer');
  });

  test('every key of the PIN pad does what it says', async ({ page }) => {
    await ask(page);
    await key(page, '7').click();
    await key(page, '8').click();
    await key(page, '0').click();
    await expect(digits(page)).toHaveText(['●', '●', '●', '']);
    await pin(page).getByRole('button', { name: 'Show Digits' }).click();
    await expect(digits(page)).toHaveText(['7', '8', '0', '']);
    await pin(page).getByTitle('Backspace').click();
    await expect(digits(page)).toHaveText(['7', '8', '', '']);
    await key(page, 'CLR').click();
    await expect(digits(page)).toHaveText(['', '', '', '']);
    await pin(page).getByRole('button', { name: 'Hide Digits' }).click();
    await expect(pin(page).getByRole('button', { name: 'Unlock SM Access' })).toBeDisabled();
  });

  test('a wrong PIN typed on the keyboard is refused with the right reason, and the right one works', async ({ page }) => {
    await ask(page);
    await pin(page).locator('.pin-display-row').click();
    await page.keyboard.type('9999', { delay: 40 });
    const alert = pin(page).locator('.pin-error-alert');
    await expect(alert).toHaveText('That PIN is not correct.');
    // Longer than the pause before the pad submits by itself: a second, empty attempt would change the reason.
    await page.waitForTimeout(400);
    await expect(alert).toHaveText('That PIN is not correct.');

    await page.waitForTimeout(1000);
    await page.keyboard.type('1234', { delay: 40 });
    await expect(pin(page)).toHaveCount(0);
    await expect(page.locator('.btn-sm-locked')).toBeVisible();
  });

  test('the unlock button works when the automatic check did not get through', async ({ page }) => {
    let attempts = 0;
    await page.route('**/api/auth/verify-pin', route => (attempts++ === 0 ? route.abort() : route.continue()));
    await ask(page);
    for (const digit of '1234') await key(page, digit).click();
    await expect(pin(page).locator('.pin-error-alert')).not.toContainText('Incorrect');

    await pin(page).getByRole('button', { name: 'Unlock SM Access' }).click();
    await expect(page.locator('.btn-sm-locked')).toBeVisible();
  });

  test('stepping back leaves the visitor a developer', async ({ page }) => {
    for (const leave of [
      () => pin(page).getByRole('button', { name: /Stay as Developer/ }).click(),
      () => page.keyboard.press('Escape'),
      () => page.locator('.pin-modal-backdrop').click({ position: { x: 5, y: 5 } })
    ]) {
      await ask(page);
      await pin(page).locator('.pin-title').click();
      await leave();
      await expect(pin(page)).toHaveCount(0);
      await expect(page.locator('#roleSelect')).toHaveValue('Developer');
    }
  });

  test('Scrum Master access can be locked again', async ({ page }) => {
    await ask(page);
    for (const digit of '1234') await key(page, digit).click();
    await page.locator('.btn-sm-locked').click();
    await expect(page.locator('#roleSelect')).toHaveValue('Developer');
    await expect(page.locator('.btn-squad-action')).toHaveCount(0);
  });

  test('the theme is remembered and refresh fetches what others changed', async ({ page }) => {
    const theme = () => page.evaluate(() => document.documentElement.dataset['theme']);
    const before = await theme();
    await page.getByTitle(/theme|mode/i).first().click();
    const after = await theme();
    expect(after).not.toBe(before);
    await page.reload({ waitUntil: 'domcontentloaded' });
    await expect(page.locator('#squadSelect')).toBeVisible();
    expect(await theme()).toBe(after);

    await page.locator('.tab-btn', { hasText: 'Team Roster' }).click();
    await expect(page.locator('.member-card')).toHaveCount(2);
    await page.request.post('/api/teammembers', { data: { name: 'Carla Dahl', email: 'carla@example.com', role: 'Developer' } });
    await page.getByTitle('Refresh Data').click();
    await expect(page.locator('.member-card')).toHaveCount(3);
  });
});
