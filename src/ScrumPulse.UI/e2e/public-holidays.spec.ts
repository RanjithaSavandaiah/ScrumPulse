import { test, expect } from './test';
import { createSquad, openTab, toast } from './helpers';

const day = (date: Date) => date.toISOString().slice(0, 10);

/** The next Monday, which is inside the sprint of the squad. */
function nextMonday(): Date {
  const date = new Date();
  do date.setUTCDate(date.getUTCDate() + 1); while (date.getUTCDay() !== 1);
  return date;
}

test('a Scrum Master enters public holidays, and only the people at that location have the day off', async ({ page }) => {
  await createSquad(page);
  await openTab(page, 'Team Roster');
  await page.getByRole('button', { name: 'Edit Bob Lund' }).click();
  await page.locator('.modal-footer').getByRole('button', { name: 'Cancel' }).click();
  await expect(page.getByLabel('Location')).toHaveCount(0);
  await page.getByRole('button', { name: 'Edit Bob Lund' }).click();
  await page.getByLabel('Location').fill('Oslo');
  await page.getByLabel('Work email (optional)').fill('bob.lund@example.com');
  await page.getByRole('button', { name: 'Save member' }).click();
  await expect(page.locator('.member-card', { hasText: 'Bob Lund' })).toContainText('Oslo');

  await page.locator('.tab-btn', { hasText: 'Leave & Capacity' }).click();
  const holidays = page.getByRole('region', { name: 'Public holidays' });
  await expect(holidays).toContainText('No public holidays from today on');
  const dialog = page.getByRole('dialog', { name: 'Add public holidays' });
  for (const button of ['Close', 'Cancel']) {
    await holidays.getByRole('button', { name: 'Add public holidays' }).click();
    await dialog.getByRole('button', { name: button }).click();
    await expect(dialog).toHaveCount(0);
  }

  const monday = nextMonday();
  await holidays.getByRole('button', { name: 'Add public holidays' }).click();
  await dialog.getByLabel('Who has the day off?').selectOption('Offshore');
  await dialog.getByLabel('Holidays, one on each line').fill('Festival');
  await expect(dialog.getByTestId('holiday-preview')).toContainText('Start with the date');
  await expect(dialog.getByRole('button', { name: 'Save holidays' })).toBeDisabled();
  await dialog.getByLabel('Holidays, one on each line').fill(`${day(monday)} Festival\n1 January 2020 New Year`);
  await dialog.getByRole('button', { name: 'Save holidays' }).click();
  await expect(dialog).toHaveCount(0);
  await expect(holidays.getByTestId('upcoming-holidays')).toContainText('Festival');
  await holidays.getByText('Past holidays (1)').click();
  await expect(holidays).toContainText('New Year');

  await expect(page.locator('.member-cap-card', { hasText: 'Anna Berg' })).toContainText('Holidays: 1d');
  await expect(page.locator('.member-cap-card', { hasText: 'Bob Lund' })).not.toContainText('Holidays');

  await page.locator('.capacity-section .section-header').getByRole('button', { name: 'Book leave' }).click();
  await page.locator('#leaveMemberSelect').selectOption({ label: await page.locator('#leaveMemberSelect option', { hasText: 'Anna Berg' }).innerText() });
  await page.locator('#leaveStartDateInput').fill(day(monday));
  await page.locator('#leaveEndDateInput').fill(day(new Date(monday.getTime() + 86_400_000)));
  await expect(page.locator('app-book-leave-modal')).toContainText('is a public holiday (Festival)');
  await expect(page.locator('.capacity-impact-preview')).toContainText('1 day(s)');
  await page.locator('app-book-leave-modal .close-btn').click();

  const remove = holidays.getByRole('button', { name: /^Remove Festival/ });
  await remove.click();
  await page.getByRole('button', { name: 'Keep it' }).click();
  await remove.click();
  await page.getByRole('button', { name: 'Remove holiday', exact: true }).click();
  await expect(toast(page).last()).toBeVisible();
  await expect(remove).toHaveCount(0);
  await expect(page.locator('.member-cap-card', { hasText: 'Anna Berg' })).not.toContainText('Holidays');
});
