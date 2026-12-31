import { test, expect } from './test';
import { createSquad, openTab } from './helpers';

for (const timezoneId of ['Asia/Kolkata', 'America/New_York']) {
  test.describe(`Dates for somebody in ${timezoneId}`, () => {
    test.use({ timezoneId });

    test('stay the same when a sprint or leave is opened and saved again', async ({ page }) => {
      const squad = await createSquad(page);
      await squad.api('put', `/api/sprints/${squad.sprint.id}`, { name: 'Sprint One', startDate: '2026-03-02T00:00:00.000Z', endDate: '2026-03-13T00:00:00.000Z', isActive: true, committedStoryPoints: 20 });
      await squad.api('post', '/api/leaves', { teamMemberId: squad.members[0].id, startDate: '2026-03-04T00:00:00.000Z', endDate: '2026-03-05T00:00:00.000Z', reason: 'Wedding' });
      const dates = (record: { startDate: string; endDate: string }) => [record.startDate.slice(0, 10), record.endDate.slice(0, 10)];

      await openTab(page, 'Work Items');
      await page.getByRole('button', { name: 'Edit Goal' }).click();
      await expect(page.locator('#sprintStartDateInput')).toHaveValue('2026-03-02');
      await page.locator('app-edit-sprint-modal').getByRole('button', { name: 'Save sprint' }).click();
      await expect(page.locator('app-edit-sprint-modal')).toHaveCount(0);
      expect(dates((await squad.api('get', '/api/sprints'))[0])).toEqual(['2026-03-02', '2026-03-13']);

      await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
      await page.locator('.schedule-select').first().selectOption('ALL');
      await page.getByTitle('Edit this leave record').click();
      await expect(page.locator('#leaveStartDateInput')).toHaveValue('2026-03-04');
      await page.locator('app-book-leave-modal').getByRole('button', { name: 'Save Changes' }).click();
      await expect(page.locator('app-book-leave-modal')).toHaveCount(0);
      expect(dates((await squad.api('get', '/api/leaves'))[0])).toEqual(['2026-03-04', '2026-03-05']);
    });
  });
}