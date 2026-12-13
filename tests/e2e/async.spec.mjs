import { expect, test, upload } from './portal.mjs';

const id = '33333333-3333-3333-3333-333333333333';
const url = '**/api/imports/' + id;

function seedImport(seed) {
  seed.execute(`
    INSERT INTO imports (id, name, content, lease_until, attempt)
    VALUES ('${id}', 'night.txt', 'E825 night duty', now() + interval '4 minutes', 1);
  `);
}

async function hold(page, pattern) {
  const started = Promise.withResolvers();
  const gate = Promise.withResolvers();
  await page.route(pattern, async (route) => {
    started.resolve();
    await gate.promise;
    await route.continue();
  }, { times: 1 });
  return { started: started.promise, release: gate.resolve };
}

test('a late receipt leaves the next upload dialog intact', async ({ page }) => {
  const post = await hold(page, '**/api/imports');
  await page.goto('/#history');
  await upload(page, 'first.txt', 'Night shift');
  await post.started;
  await page.keyboard.press('Escape');
  await page.locator('#upload').click();
  post.release();
  await expect(page.locator('.filename')).toHaveText('first.txt');
  await expect(page.locator('#uploader')).toBeVisible();
  await expect(page.locator('#send .primary')).toBeEnabled();
  await expect(page.locator('#detail')).toBeHidden();
});

test('navigation cancels the outstanding card read', async ({ page, seed }) => {
  seedImport(seed);
  const card = await hold(page, url);
  await page.goto('/#history');
  await page.locator('.filename').click();
  await card.started;
  const aborted = page.waitForEvent('requestfailed', { predicate: r => r.url().endsWith(id), timeout: 5000 });
  await page.locator('a[data-page=billing]').click();
  await expect(page.locator('.metrics strong').first()).toBeVisible();
  card.release();
  await aborted;
  await expect(page.locator('#detail')).toBeHidden();
});

test('changing weeks cancels the obsolete request', async ({ page }) => {
  await page.goto('/');
  await expect(page.locator('#date')).toHaveValue('2026-12-14');
  const week = await hold(page, '**/api/schedule?from=2026-12-21');
  await page.locator('#forward').click();
  await week.started;
  const aborted = page.waitForEvent('requestfailed', { predicate: r => r.url().endsWith('2026-12-21'), timeout: 5000 });
  await page.locator('#forward').click();
  await expect(page.locator('#date')).toHaveValue('2026-12-28');
  week.release();
  await aborted;
});

test('two Next clicks while loading move forward one page', async ({ page, seed }) => {
  seed.execute(`
    INSERT INTO imports (id, name, content, stage, method)
    SELECT gen_random_uuid(), n || '.txt', 'note', 'Failed', 'agent'
    FROM generate_series(1, 51) AS n;
  `);
  const second = await hold(page, '**/api/imports?offset=50*');
  await page.goto('/#history');
  await expect(page.locator('.filename')).toHaveCount(50);
  await page.locator('#next').evaluate(button => { button.click(); button.click(); });
  await second.started;
  second.release();
  await expect(page.locator('.pagination span')).toHaveText('Page 2');
  await expect(page.locator('.filename')).toHaveCount(1);
});

test('polling recovers from a transient failure', async ({ page, seed }) => {
  seedImport(seed);
  await page.goto('/#history');
  await page.locator('.filename').click();
  await expect(page.locator('#detail')).toContainText('Processing file');
  await page.route(url, route => route.fulfill({ status: 503, json: { title: 'Retry later' } }), { times: 1 });
  seed.execute(`UPDATE imports SET stage = 'Failed', issue = 'Timed out' WHERE id = '${id}'`);
  await expect(page.locator('#toast')).toHaveText('Retry later');
  await expect(page.locator('#detail')).toContainText('Timed out');
});

test('jumping to a published shift refreshes its week once', async ({ page }) => {
  await page.goto('/#history');
  const detail = await upload(page, 'week.csv', 'employee_id,shift_date,start_time,end_time\nE825,2026-12-16,20:00,08:00');
  const jump = detail.getByRole('button', { name: 'View schedule' });
  await expect(jump).toBeVisible();
  const requests = [];
  page.on('request', request => {
    if (request.url().includes('/api/schedule?')) requests.push(request.url());
  });
  await jump.click();
  await expect(page.locator('.slot')).toHaveCount(1);
  expect(requests).toHaveLength(1);
});
