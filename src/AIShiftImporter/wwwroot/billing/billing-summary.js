/** @import { DailyUsage } from '../api/contracts.js' */

/** @param {DailyUsage} row */
export const unspecified = (row) => Math.max(0, row.total - row.input - row.output);

/** @param {DailyUsage[]} rows */
export function summarize(rows) {
  const totals = { total: 0, input: 0, output: 0, calls: 0, missing: 0, unclassified: 0 };
  for (const row of rows) {
    totals.total += row.total;
    totals.input += row.input;
    totals.output += row.output;
    totals.calls += row.calls;
    totals.missing += row.missing;
    totals.unclassified += unspecified(row);
  }
  return totals;
}
