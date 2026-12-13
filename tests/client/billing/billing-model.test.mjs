import assert from 'node:assert/strict';
import test from 'node:test';
import { chartScale } from '../../../src/AIShiftImporter/wwwroot/billing/billing-chart.js';
import { summarize } from '../../../src/AIShiftImporter/wwwroot/billing/billing-summary.js';
import { lastDays, validPeriod } from '../../../src/AIShiftImporter/wwwroot/billing/billing-period.js';

test('partial reports keep known totals separate from missing model calls', () => {
  const rows = [
    { total: 130, input: 100, output: 5, calls: 2, missing: 0 },
    { total: 10, input: 8, output: 2, calls: 2, missing: 1 },
  ];
  assert.deepEqual(summarize(rows), {
    total: 140, input: 108, output: 7, calls: 4, missing: 1, unclassified: 25,
  });
});

test('an incomplete legacy report cannot produce a negative bar segment', () => {
  const rows = [{ total: 0, input: 100, output: 0, calls: 1, missing: 1 }];
  assert.equal(summarize(rows).unclassified, 0);
});

test('empty data produces an integer axis and zero metrics', () => {
  assert.deepEqual(chartScale([]), { step: 1, max: 4, interval: 1, width: 500 });
  assert.ok(Object.values(summarize([])).every(value => value === 0));
});

test('the scale covers the peak and spaces labels across long periods', () => {
  const rows = Array.from({ length: 366 }, () => ({ total: 0 }));
  rows[190].total = 1040;
  assert.deepEqual(chartScale(rows), { step: 300, max: 1200, interval: 41, width: 5490 });
});

test('billing presets use UTC dates and validation rejects incomplete ranges', () => {
  assert.deepEqual(lastDays(2, new Date('2026-12-31T23:00-03:00')), { from: '2026-12-31', to: '2027-01-01' });
  assert.equal(validPeriod(NaN, Date.now()), false);
});
