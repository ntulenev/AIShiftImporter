import assert from 'node:assert/strict';
import test from 'node:test';
import { createWeeklySchedule } from '../../../src/AIShiftImporter/wwwroot/schedule/schedule-model.js';

const employees = [
  { id: 'A', name: 'Anna Walker', team: 'Support' },
  { id: 'B', name: 'Paul Morgan', team: 'Infrastructure' },
];
const shift = (start, end, employeeId = 'A') => ({ start, end, employeeId, importId: 'source' });
function week(shifts, filters = {}, day = '2027-01-03') {
  return createWeeklySchedule({ employees, shifts }, new Date(day + 'T12:00:00'), { team: '', query: '', ...filters });
}

test('the start day owns the entire overnight shift across weeks and years', () => {
  const model = week([
    shift('2026-12-27T20:00', '2026-12-28T08:00'),
    shift('2027-01-03T19:00', '2027-01-04T07:00'),
    shift('2027-01-04T12:00', '2027-01-04T17:00'),
  ]);
  assert.equal(model.days[0].key, '2026-12-28');
  assert.equal(model.totalHours, 12);
  assert.equal(model.totalShifts, 1);
  assert.equal(model.employees[0].cells[6][0].overnight, true);
  assert.deepEqual(model.days.map(day => day.count), [0, 0, 0, 0, 0, 0, 1]);
});

test('team and search apply to totals without changing the employee index or the empty-week flag', () => {
  const shifts = [shift('2027-01-01T13:00', '2027-01-01T17:00', 'B'), shift('2027-01-01T10:00', '2027-01-01T12:00')];
  const model = week(shifts, { query: '  MORGAN ', team: 'Infrastructure' });
  assert.equal(model.employees[0].index, 1);
  assert.equal(model.totalHours, 4);
  assert.equal(model.days[4].count, 1);
  assert.equal(model.employees[0].cells[4][0].kind, 'evening');
  const empty = week(shifts, { query: 'missing' });
  assert.equal(empty.hasStarts, true);
  assert.equal(empty.totalShifts, 0);
  assert.equal(week([]).hasStarts, false);
});

test('multiple shifts per day preserve order and round only after summing minutes', () => {
  const model = week([
    shift('2027-01-01T04:50', '2027-01-01T05:00'),
    shift('2027-01-01T05:00', '2027-01-01T05:10'),
    shift('2027-01-01T20:00', '2027-01-01T20:10'),
  ]);
  assert.equal(model.totalHours, 0.5);
  assert.equal(model.employees[0].hours, 0.5);
  assert.deepEqual(model.employees[0].cells[4].map(assignment => assignment.kind), ['night', 'day', 'night']);
});

test('daylight saving transitions use the local wall clock', () => {
  const day = '2026-03-08';
  const model = week([shift(day + 'T01:00', day + 'T04:00')], {}, day);
  assert.equal(model.totalHours, 3);
});
