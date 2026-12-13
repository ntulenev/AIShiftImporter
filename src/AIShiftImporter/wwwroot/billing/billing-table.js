import { day, number } from './billing-format.js';

/** @import { DailyUsage } from '../api/contracts.js' */

/** @param {DailyUsage[]} rows */
export function billingTable(rows) {
  return rows
    .slice()
    .reverse()
    .map(
      (row) => `<tr>
    <th>${day(row.day)}, ${row.day.slice(0, 4)}</th><td>${number(row.imports)}</td>
    <td>${number(row.calls)}</td><td>${number(row.input)}</td>
    <td>${number(row.output)}</td><td><strong>${number(row.total)}</strong></td></tr>`,
    )
    .join('');
}
