import { unspecified } from './billing-summary.js';
import { day, number } from './billing-format.js';

/** @import { DailyUsage } from '../api/contracts.js' */

const divisions = 4;

/** @param {DailyUsage[]} rows */
export function chartScale(rows) {
  const peak = Math.max(1, ...rows.map((row) => row.total));
  const unit = Math.max(1, 10 ** (Math.floor(Math.log10(peak)) - 1));
  const step = Math.ceil(peak / (divisions * unit)) * unit;
  return {
    step,
    max: step * divisions,
    width: Math.max(500, rows.length * 15),
    interval: Math.max(1, Math.ceil(rows.length / 9)),
  };
}

/** @param {HTMLElement} bars @param {DailyUsage[]} rows */
export function renderChart(bars, rows) {
  const { max, step, width, interval } = chartScale(rows);
  bars.style.minWidth = width + 'px';
  bars.innerHTML = rows
    .map((row, index) => {
      const label = day(row.day);
      const unsplit = unspecified(row);
      return `<div class="column" title="${label} · ${number(row.total)} tokens">
      <div class="bar" style="height:${(row.total / max) * 100}%">
        <div class="unsplit" style="flex:${unsplit}"></div>
        <div class="output" style="flex:${row.output}"></div>
        <div class="input" style="flex:${row.input}"></div>
      </div>
      <span>${index % interval === 0 ? label : ''}</span>
    </div>`;
    })
    .join('');
  for (let i = 0; i <= divisions; i++) {
    const tick = bars.ownerDocument.createElement('span');
    tick.className = 'tick';
    tick.style.bottom = (i / divisions) * 100 + '%';
    tick.textContent = number(i * step);
    bars.append(tick);
  }
}
