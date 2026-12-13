import { expect, test } from './portal.mjs';

test('billing counts calls across UTC midnight and keeps partial usage visible', async ({ page, seed }) => {
  seed.execute(`
    INSERT INTO token_usage
      (import_id, attempt, turn, model, recorded_at, input_tokens, output_tokens, total_tokens)
    VALUES
      ('11111111-1111-1111-1111-111111111111', 1, 1, 'fixture', '2026-12-16 23:59Z', 1000, 40, 1040),
      ('11111111-1111-1111-1111-111111111111', 1, 2, 'fixture', '2026-12-17 00:00Z', 60, 10, 70),
      ('11111111-1111-1111-1111-111111111111', 1, 3, 'fixture', '2026-12-17 00:10Z', null, null, 25),
      ('22222222-2222-2222-2222-222222222222', 1, 1, 'fixture', '2026-12-17 00:15Z', null, null, null);
  `);
  await page.goto('/#billing');
  const days = page.getByRole('table', { name: 'Daily token counts' }).locator('tbody tr');
  await expect(days).toHaveCount(30);
  await expect(page.locator('.metrics strong')).toHaveText(['1,135', '1,060', '50', '4']);
  await expect(days.first().locator('th,td')).toHaveText(['Dec 17, 2026', '2', '3', '60', '10', '95']);
  await expect(page.getByTitle('Dec 16 · 1,040 tokens')).toBeVisible();
  await expect(page.locator('.billing-note')).toContainText('25 tokens have no input/output breakdown');
  await expect(page.locator('.billing-note')).toContainText('no usage report');
  await page.getByRole('button', { name: '7 days' }).click();
  await expect(days).toHaveCount(7);
  const from = page.getByLabel('First UTC day');
  const to = page.getByLabel('Last UTC day');
  await expect(from).toHaveValue('2026-12-11');
  await expect(to).toHaveValue('2026-12-17');
  await from.fill('2026-12-16');
  await to.fill('2026-12-16');
  await page.getByRole('button', { name: 'Apply' }).click();
  await expect(days).toHaveCount(1);
  await expect(page.locator('.metrics strong')).toHaveText(['1,040', '1,000', '40', '1']);
  await expect(page.getByText('Unspecified')).toBeHidden();
  await expect(page.locator('.billing-note')).toBeEmpty();
});

test('history pagination resets when switching to the review queue', async ({ page, seed }) => {
  seed.execute(`
    INSERT INTO imports (id, name, content, created_at, stage, method, issue)
    SELECT gen_random_uuid(), 'report-' || n || '.txt', 'note', now() - n * interval '1 minute',
           'Failed', 'agent', 'Processing timed out.'
    FROM generate_series(1, 51) AS n;
  `);
  await page.goto('/#history');
  const files = page.getByRole('table', { name: 'Imports' });
  await expect(files.getByRole('button')).toHaveCount(50);
  await expect(page.getByRole('button', { name: 'Previous' })).toBeDisabled();
  await page.getByRole('button', { name: 'Next', exact: true }).click();
  await expect(files.getByRole('button')).toHaveCount(1);
  await expect(page.getByRole('button', { name: 'Next', exact: true })).toBeDisabled();
  await files.getByRole('button', { name: 'report-51.txt' }).click();
  const details = page.getByRole('dialog');
  await expect(details).toContainText('Processing timed out.');
  await expect(details).toContainText('AI agent');
  await expect(details.getByRole('button', { name: 'Approve & publish' })).toHaveCount(0);
  await details.getByRole('button', { name: 'Close' }).click();
  await page.getByRole('link', { name: 'Review queue' }).click();
  await expect(files).toContainText('All caught up');
  await expect(page.getByRole('button', { name: 'Previous' })).toBeHidden();
  await page.getByRole('link', { name: 'Import history' }).click();
  await expect(files.getByRole('button').first()).toHaveText('report-1.txt');
});

test('a refresh recovers from an unavailable schedule without reloading the page', async ({ page }) => {
  await page.route('**/api/schedule?*', (route) =>
    route.fulfill({ status: 503, json: { title: 'Schedule unavailable' } }), { times: 1 });
  await page.goto('/');
  await expect(page.getByRole('alert')).toHaveText('Schedule unavailable');
  await expect(page.getByRole('status')).toHaveText('Offline');
  await page.getByRole('button', { name: 'Refresh data' }).click();
  await expect(page.getByRole('status')).toHaveText('Connected');
  await expect(page.getByRole('alert')).toBeHidden();
  await expect(page.getByRole('table')).toContainText('Anna Walker');
});

test('mobile navigation keeps tables scrollable inside the workspace', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/#unknown');
  await expect(page.getByRole('heading', { name: 'Shift schedule' })).toBeVisible();
  await page.getByLabel('Find employee').fill('no match');
  await expect(page.getByText('No matching employees')).toBeVisible();
  await page.getByRole('button', { name: 'API guide' }).click();
  await expect(page.getByRole('dialog')).toContainText('POST /api/imports');
  await page.keyboard.press('Escape');
  for (const [label, content] of [
    ['Review queue', 'All caught up'],
    ['Import history', 'No imports yet'],
    ['Billing', 'No tokens reported'],
    ['Schedule', 'No matching employees'],
  ]) {
    const link = page.getByRole('link', { name: label, exact: true });
    await expect(link).toBeInViewport();
    await link.click();
    await expect(page.getByText(content, { exact: false })).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
  }
});
