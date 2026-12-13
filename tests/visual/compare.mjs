import { chromium } from '@playwright/test';
import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { resolve, sep } from 'node:path';
import assert from 'node:assert/strict';

const root = resolve('src/AIShiftImporter/wwwroot');
const recording = process.argv[2] === '--record';
const output = resolve('artifacts/visual', recording ? 'baseline' : 'current');
const widths = [1440, 1300, 1180, 840, 700, 490, 390];
await mkdir(output, { recursive: true });
const employee = { id: 'E104', name: 'Anna Walker', team: 'Support' };
const draft = { employeeId: employee.id, date: '2026-12-16', start: '20:00', end: '08:00' };
const job = {
  id: '00000000-0000-0000-0000-000000000001', name: 'support.txt', status: 'failed',
  method: 'agent', pending: true, stage: 'Pending', count: 0, createdAt: '2026-12-16T08:00:00Z',
  issue: 'Check the employee number.', rows: [draft], trace: [{ action: 'Source evidence', detail: 'Night duty' }],
};
const schedule = { employees: [employee], pending: 1, shifts: [
  { employeeId: employee.id, start: '2026-12-16T20:00:00', end: '2026-12-17T08:00:00', importId: job.id },
] };
const billing = Array.from({ length: 30 }, (_, i) => ({
  day: new Date(Date.UTC(2026, 10, 18 + i)).toISOString().slice(0, 10),
  input: 100 + i * 10, output: 100, total: 200 + i * 10, calls: 2, imports: 1, missing: 0,
}));
const browser = await chromium.launch();
const errors = [];
try {
  for (const width of widths) {
    const page = await browser.newPage({ viewport: { width, height: width === 390 ? 844 : 900 },
      locale: 'en-US', timezoneId: 'America/Los_Angeles' });
    page.on('pageerror', e => errors.push(e.message));
    await page.clock.setFixedTime(new Date('2026-12-17T01:00Z'));
    await page.route('**/*', async route => {
      const url = new URL(route.request().url());
      if (url.hostname !== 'portal.test') return route.abort();
      const path = url.pathname;
      if (path.endsWith('/source')) return route.fulfill({ body: 'Night duty' });
      const json = new Map([
        ['/api/settings', { aiEnabled: false }], ['/api/schedule', schedule], ['/api/billing', billing],
        ['/api/imports', [job]], ['/api/imports/' + job.id, job],
      ]).get(path);
      if (json) return route.fulfill({ json });
      const file = resolve(root, path === '/' ? 'index.html' : path.slice(1));
      assert.ok(file.startsWith(root + sep));
      return route.fulfill({ path: file });
    });
    const capture = async name => {
      const file = width + '-' + name + '.png';
      const image = await page.screenshot({ animations: 'disabled', caret: 'hide', fullPage: true });
      await writeFile(resolve(output, file), image);
      if (!recording) {
        const original = await readFile(resolve('artifacts/visual/baseline', file));
        if (!image.equals(original)) errors.push(file);
      }
    };
    for (const [tab, ready] of [['schedule', '.slot'], ['history', '.filename'], ['review', '.files small'],
      ['billing', '.column']]) {
      await page.goto('http://portal.test/?view=' + tab + '#' + tab);
      await page.locator(ready).first().waitFor({ timeout: 5000 });
      await page.locator('#pending:text("1")').waitFor();
      await capture(tab);
      if (tab === 'review') {
        await page.locator('.filename').click();
        await page.locator('#preview pre:text("Night duty")').waitFor({ timeout: 5000 });
        await capture('detail');
      }
      if (tab === 'schedule') {
        await page.locator('#upload').click();
        await page.locator('#notice:text("AI is off")').waitFor();
        await capture('upload');
      }
    }
    await page.close();
  }
} finally {
  await browser.close();
}
assert.deepEqual(errors, []);
console.log(widths.length * 6, recording ? 'screenshots recorded' : 'screenshots verified');
