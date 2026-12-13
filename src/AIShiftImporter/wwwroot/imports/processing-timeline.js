import { esc } from '../shared/format.js';

/** @param {import('../api/contracts.js').Evidence[]} trace */
export function processingTimeline(trace) {
  const steps = trace
    .map((item) => `<li><strong>${esc(item.action)}</strong><p>${esc(item.detail)}</p></li>`)
    .join('');
  return steps ? '<h3>Processing timeline</h3><ol>' + steps + '</ol>' : '';
}
