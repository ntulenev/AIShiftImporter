/** @param {Date} value */
const iso = (value) => value.toISOString().slice(0, 10);

const millisecondsPerDay = 86400000;
const maximumDays = 366;

/** @param {number} size @param {Date} end */
export function lastDays(size, end) {
  const start = new Date(end);
  start.setUTCDate(end.getUTCDate() - size + 1);
  return { from: iso(start), to: iso(end) };
}

/** @param {number} first @param {number} last */
export function validPeriod(first, last) {
  const days = (last - first) / millisecondsPerDay + 1;
  return Number.isInteger(days) && days >= 1 && days <= maximumDays;
}
