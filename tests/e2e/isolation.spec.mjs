import { expect, test } from './portal.mjs';

test('billing, history and the queue work without loading the schedule', async ({ page, seed }) => {
  seed.execute(`
    INSERT INTO imports (id, name, content, stage, method, issue)
    VALUES (gen_random_uuid(), 'pending.txt', 'note', 'Pending', 'file', 'Check the number');
  `);
  const reads = [];
  await page.route('**/api/schedule?*', (route) => {
    reads.push(route.request().url());
    return route.fulfill({ status: 503 });
  });
  await page.goto('/#billing');
  await expect(page.locator('#pending')).toHaveText('1');
  await expect(page.locator('.metrics strong')).toHaveCount(4);
  await page.locator('a[data-page=history]').click();
  await expect(page.locator('.filename')).toHaveText('pending.txt');
  await page.locator('a[data-page=review]').click();
  await expect(page.locator('.files small')).toHaveText('Check the number');
  await expect(page.locator('#connection')).toHaveText('Connected');
  expect(reads).toEqual([]);
});

test('a full review page keeps the exact badge count and an unavailable badge leaves billing usable', async ({ page, seed }) => {
  seed.execute(`
    INSERT INTO imports (id, name, content, stage, method, issue)
    SELECT gen_random_uuid(), n || '.txt', 'note', 'Pending', 'file', 'Check the number'
    FROM generate_series(1, 51) AS n;
  `);
  await page.goto('/#review');
  await expect(page.locator('.filename')).toHaveCount(50);
  await expect(page.locator('#pending')).toHaveText('51');
  await page.route('**/api/schedule?*', route => route.fulfill({ status: 503 }));
  await page.locator('a[data-page=billing]').click();
  await expect(page.locator('#pending')).toBeHidden();
  await expect(page.locator('.metrics strong')).toHaveCount(4);
  await expect(page.locator('#connection')).toHaveText('Connected');
  await expect(page.locator('#error')).toBeHidden();
});
