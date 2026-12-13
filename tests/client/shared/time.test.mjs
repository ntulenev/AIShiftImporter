import assert from 'node:assert/strict';
import test from 'node:test';
import { stamp } from '../../../src/AIShiftImporter/wwwroot/shared/format.js';
import { addDays, createWeeklySchedule, dateKey } from '../../../src/AIShiftImporter/wwwroot/schedule/schedule-model.js';
import { lastDays } from '../../../src/AIShiftImporter/wwwroot/billing/billing-period.js';

test('local calendar arithmetic retains four-digit years through the first century', () => {
  const start = new Date('0099-12-31T12:00:00');
  assert.equal(dateKey(start), '0099-12-31');
  assert.equal(dateKey(addDays(start, 1)), '0100-01-01');
});

for (const [zone, stampDay, change] of [
  ['America/Los_Angeles', 'Dec 31, 2026', '2026-03-08'],
  ['Europe/Berlin', 'Jan 1, 2027', '2026-10-25'],
  ['Asia/Tokyo', 'Jan 1, 2027', '2026-03-29'],
]) {
  test('local schedule and history keep UTC billing independent in ' + zone, (t) => {
    const original = process.env.TZ;
    t.after(() => {
      if (original === undefined) delete process.env.TZ;
      else process.env.TZ = original;
    });
    process.env.TZ = zone;
    const instant = '2027-01-01T00:15:00Z';
    assert.ok(stamp(instant).includes(stampDay));
    assert.deepEqual(lastDays(1, new Date(instant)), { from: '2027-01-01', to: '2027-01-01' });
    const data = {
      employees: [{ id: 'A', name: 'Anna', team: 'Support' }],
      shifts: [{ employeeId: 'A', start: change + 'T01:00:00', end: change + 'T04:00:00' }],
    };
    const week = createWeeklySchedule(data, new Date(change + 'T12:00:00'), { team: '', query: '' });
    assert.equal(week.totalHours, 3);
    assert.equal(week.days[6].key, change);
  });
}
