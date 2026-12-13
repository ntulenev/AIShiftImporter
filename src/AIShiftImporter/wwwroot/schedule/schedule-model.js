/** @import { Schedule, Shift } from '../api/contracts.js' */
/** @param {Date} date */
export function dateKey(date) {
  const year = String(date.getFullYear()).padStart(4, '0');
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return [year, month, day].join('-');
}
/** @param {Date} date @param {number} n */
export function addDays(date, n) {
  const result = new Date(date);
  result.setHours(12, 0, 0, 0);
  result.setDate(result.getDate() + n);
  return result;
}
/** @param {Date} date */
export const monday = (date) => addDays(date, -((date.getDay() + 6) % 7));

const millisecondsPerHour = 3600000;
/** @param {number} milliseconds */
const toHours = (milliseconds) => Number((milliseconds / millisecondsPerHour).toFixed(1));

/** Local wall-clock hours use a fixed offset so browser DST changes have no effect.
 * @param {Shift} shift
 */
function nominalDuration(shift) {
  return Date.parse(shift.end + 'Z') - Date.parse(shift.start + 'Z');
}

/** @param {Shift} shift */
function describeShift(shift) {
  const overnight = shift.end.slice(0, 10) !== shift.start.slice(0, 10);
  const hour = Number(shift.start.slice(11, 13));
  /** @type {'night'|'evening'|'day'} */
  const kind = overnight || hour >= 20 || hour < 5 ? 'night' : hour >= 13 ? 'evening' : 'day';
  return { ...shift, overnight, kind };
}

/**
 * Local shifts belong to the week in which they start, including all overnight hours.
 * @param {Schedule} data
 * @param {Date} week
 * @param {{team:string, query:string}} filters
 */
export function createWeeklySchedule(data, week, filters) {
  const start = monday(week);
  const days = Array.from({ length: 7 }, (_, index) => {
    const date = addDays(start, index);
    return { date, key: dateKey(date), count: 0 };
  });
  const byDate = new Map(days.map((day, index) => [day.key, index]));
  const query = filters.query.trim().toLowerCase();
  const employees = data.employees.flatMap((employee, index) => {
    if (filters.team && employee.team !== filters.team) return [];
    if (!(employee.name + ' ' + employee.id).toLowerCase().includes(query)) return [];
    /** @type {ReturnType<typeof describeShift>[][]} */
    const cells = days.map(() => []);
    return [{ ...employee, index, cells, milliseconds: 0 }];
  });
  const byId = new Map(employees.map((employee) => [employee.id, employee]));
  let totalShifts = 0;
  let milliseconds = 0;
  let hasStarts = false;
  for (const shift of data.shifts) {
    const index = byDate.get(shift.start.slice(0, 10));
    if (index === undefined) continue;
    hasStarts = true;
    const employee = byId.get(shift.employeeId);
    if (!employee) continue;
    const duration = nominalDuration(shift);
    employee.cells[index].push(describeShift(shift));
    employee.milliseconds += duration;
    days[index].count++;
    totalShifts++;
    milliseconds += duration;
  }
  return {
    days, hasStarts, totalShifts, totalHours: toHours(milliseconds),
    employees: employees.map(({ milliseconds, ...row }) => ({ ...row, hours: toHours(milliseconds) })),
  };
}

/** @typedef {ReturnType<typeof describeShift>} ShiftSlot */
/** @typedef {ReturnType<typeof createWeeklySchedule>} WeeklySchedule */
