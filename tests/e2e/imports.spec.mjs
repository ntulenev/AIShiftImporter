import { readFile } from 'node:fs/promises';
import { expect, test, upload } from './portal.mjs';

test('expired originals retain history without a broken download link', async ({ page, seed }) => {
  seed.execute(`
    INSERT INTO imports (id, name, content, stage, method)
    VALUES (gen_random_uuid(), 'expired.txt', NULL, 'Rejected', 'agent');
  `);
  await page.goto('/#history');
  await page.getByRole('button', { name: 'expired.txt' }).click();
  const details = page.getByRole('dialog');
  await expect(details).toContainText('Original file expired');
  await expect(details.getByRole('link', { name: 'Download original' })).toHaveCount(0);
});

const header = 'employee_id,shift_date,start_time,end_time\n';

test('an open import updates from processing to the agent timeline without a reload', async ({ page, seed }) => {
  const id = '33333333-3333-3333-3333-333333333333';
  seed.execute(`
    INSERT INTO imports (id, name, content, lease_until, attempt)
    VALUES ('${id}', 'night.txt', 'E825 night duty', now() + interval '4 minutes', 1);
  `);
  await page.goto('/#history');
  await page.getByRole('button', { name: 'night.txt' }).click();
  const details = page.getByRole('dialog');
  await expect(details).toContainText('Processing file');
  await expect(details.getByRole('button', { name: 'View schedule' })).toHaveCount(0);
  seed.execute(`
    BEGIN;
    UPDATE imports SET stage = 'Imported', method = 'agent', shift_count = 1, lease_until = NULL,
      drafts = '[{"EmployeeId":"E825","Date":"2026-12-16","Start":"20:00","End":"08:00"}]',
      trace = '[
        {"Action":"Step 1","Detail":"lookup_employees · 745 tokens"},
        {"Action":"Step 2","Detail":"submit_roster · 930 tokens"},
        {"Action":"Source evidence","Detail":"E825 night duty"},
        {"Action":"Imported","Detail":"1 shift published"}
      ]'
    WHERE id = '${id}';
    INSERT INTO shifts (employee_id, starts, ends, import_id)
    VALUES ('E825', '2026-12-16 20:00', '2026-12-17 08:00', '${id}');
    COMMIT;
  `);
  await expect(details).toContainText('AI agent');
  await expect(details).not.toContainText('Processing file');
  await expect(details.getByRole('listitem').locator('p')).toHaveText([
    'lookup_employees · 745 tokens', 'submit_roster · 930 tokens', 'E825 night duty', '1 shift published',
  ]);
  await details.getByRole('button', { name: 'View schedule' }).click();
  await expect(page.getByRole('row').filter({ hasText: 'Paul Morgan' })).toContainText('20:00–08:00');
});

test('a submitted CSV publishes overnight hours and links the calendar back to the original', async ({ page }) => {
  await page.goto('/');
  await expect(page.getByText('No shifts start this week.', { exact: false })).toBeVisible();
  const file = header + 'E825,2026-12-16,20:00,08:00\nE104,2026-12-14,08:00,16:30';
  const details = await upload(page, 'weekly.csv', file);
  await expect(details).toContainText('2 published');
  await expect(details).toContainText('CSV reader');
  await expect(details.getByText('Processing timeline')).toBeVisible();
  await expect(details.getByRole('row').filter({ hasText: 'E825' })).toContainText('08:00 +1');
  const id = await details.locator('code').innerText();
  await details.getByRole('button', { name: 'View schedule' }).click();
  await page.reload();
  const calendar = page.getByRole('table', { name: 'Weekly schedule' });
  await expect(page.locator('#subtitle')).toContainText('20.5 scheduled hours');
  await expect(calendar.getByRole('row').filter({ hasText: 'Anna Walker' })).toContainText('8.5h');
  await page.getByLabel('Filter by team').selectOption({ label: 'Infrastructure' });
  await expect(calendar).not.toContainText('Anna Walker');
  await page.getByLabel('Find employee').fill(' e825 ');
  await expect(page.locator('#subtitle')).toContainText('12 scheduled hours');
  await expect(calendar.locator('tbody tr')).toHaveCount(1);
  await page.getByRole('button', { name: 'Next week' }).click();
  await expect(page.getByLabel('Choose a date')).toHaveValue('2026-12-21');
  await expect(calendar).not.toContainText('20:00');
  await page.getByRole('button', { name: 'Previous week' }).click();
  await calendar.getByRole('button', { name: /20:00–08:00/ }).click();
  await expect(details.locator('code')).toHaveText(id);
  const downloaded = page.waitForEvent('download');
  await details.getByRole('link', { name: 'Download original' }).click();
  const download = await downloaded;
  expect(download.suggestedFilename()).toBe('weekly.csv');
  expect(await readFile(await download.path(), 'utf8')).toBe(file);
});

test('a coordinator fixes an unknown ID, resolves an overlap and publishes only the corrected row', async ({ page }) => {
  await page.goto('/#review');
  const original = header + 'E999,2026-12-16,08:00,16:00';
  const details = await upload(page, 'correction.csv', original);
  await expect(details.getByText('Needs review')).toBeVisible();
  await details.getByRole('button', { name: 'Close' }).click();
  await page.reload();
  await expect(page.locator('#pending')).toHaveText('1');
  await page.getByRole('button', { name: 'correction.csv' }).click();
  await expect(details.locator('pre')).toHaveText(original);
  await expect(details).toContainText('E999 is missing');
  const employee = details.getByLabel('Employee', { exact: true });
  await expect(employee).toHaveValue('');
  await employee.selectOption('E104');
  // Simulate a layout change without changing the meaning of the correction.
  await details.locator('#rows .editrow').evaluate(row => row.prepend(row.querySelector('[name="end"]')));
  await details.getByRole('button', { name: 'Add shift' }).click();
  await employee.last().selectOption('E104');
  await details.getByLabel('Shift date').last().fill('2026-12-16');
  await details.getByLabel('Start time').last().fill('15:00');
  await details.getByLabel('End time').last().fill('22:00');
  const approve = details.getByRole('button', { name: 'Approve & publish' });
  await approve.click();
  await expect(details.getByRole('alert')).toContainText('Overlapping shifts');
  await expect(employee.first()).toHaveValue('E104');
  await details.getByRole('button', { name: 'Remove shift' }).last().click();
  await approve.click();
  await expect(page.getByText('Schedule published')).toBeVisible();
  await expect(page.getByText(/All caught up/)).toBeVisible();
  await expect(page.locator('#pending')).toBeHidden();
  await page.getByRole('link', { name: 'Import history' }).click();
  await page.reload();
  const row = page.getByRole('row').filter({ hasText: 'correction.csv' });
  await expect(row).toContainText('Manual');
  await expect(row).toContainText('Imported');
  await row.getByRole('button').click();
  await details.getByRole('button', { name: 'View schedule' }).click();
  await expect(page.getByRole('row').filter({ hasText: 'Anna Walker' })).toContainText('08:00–16:00');
  await expect(page.locator('.week button')).toHaveCount(1);
});

test('rejecting a text import requires confirmation and leaves the schedule empty', async ({ page }) => {
  await page.goto('/#review');
  const note = '<strong>Unassigned shift</strong>';
  const details = await upload(page, 'unknown.txt', note);
  await expect(details.locator('pre')).toHaveText(note);
  await expect(details.locator('pre strong')).toHaveCount(0);
  const reject = details.getByRole('button', { name: 'Reject file' });
  page.once('dialog', (dialog) => dialog.dismiss());
  await reject.click();
  await expect(details).toBeVisible();
  page.once('dialog', (dialog) => dialog.accept());
  await reject.click();
  await expect(page.getByText('File rejected')).toBeVisible();
  await page.getByRole('link', { name: 'Import history' }).click();
  await expect(page.getByRole('row').filter({ hasText: 'unknown.txt' })).toContainText('Rejected');
  await page.getByRole('link', { name: 'Schedule', exact: true }).click();
  await expect(page.locator('#subtitle')).toContainText('0 scheduled hours');
});

test('a failed upload keeps the dialog usable and creates no history entry', async ({ page }) => {
  await page.goto('/#history');
  await upload(page, 'empty.txt', '');
  const form = page.getByRole('dialog');
  await expect(form.getByRole('alert')).toContainText('nonempty file');
  await expect(form.getByRole('button', { name: 'Start import' })).toBeEnabled();
  await form.getByRole('button', { name: 'Cancel' }).click();
  await page.reload();
  await expect(page.getByText(/No imports yet/)).toBeVisible();
});
