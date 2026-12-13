import { bindSelectors } from '../shared/dom.js';
import { lastDays, validPeriod } from './billing-period.js';
import { number } from './billing-format.js';
import { summarize } from './billing-summary.js';
import { renderChart } from './billing-chart.js';
import { billingTable } from './billing-table.js';

/** @import { DailyUsage } from '../api/contracts.js' */
/**
 * @param {Document} document
 * @param {() => void} refresh
 * @param {import('../api/billing-api.js').BillingApi} api
 */
export function createBilling(document, refresh, api) {
  const panel = bindSelectors(document).one('#billing');
  const { one: $, all } = bindSelectors(panel);
  const from = /** @type {HTMLInputElement} */ ($('#from'));
  const to = /** @type {HTMLInputElement} */ ($('#to'));
  let activeRange = { from: '', to: '' };
  function applyRange() {
    activeRange = { from: from.value, to: to.value };
    to.setCustomValidity('');
  }
  $('form').oninput = () => to.setCustomValidity('');
  /** @param {number} size */
  function preset(size) {
    const period = lastDays(size, new Date());
    from.value = period.from;
    to.value = period.to;
    applyRange();
    for (const button of all('[data-days]')) {
      button.classList.toggle('selected', Number(button.dataset.days) === size);
    }
  }
  preset(30);
  for (const button of all('[data-days]')) {
    button.onclick = () => {
      preset(Number(button.dataset.days));
      refresh();
    };
  }
  $('form').onsubmit = (event) => {
    event.preventDefault();
    if (!validPeriod(from.valueAsNumber, to.valueAsNumber)) {
      to.setCustomValidity('Choose a range of 1 to 366 days.');
      to.reportValidity();
      return;
    }
    applyRange();
    for (const button of all('[data-days]')) button.classList.remove('selected');
    refresh();
  };
  /** @param {DailyUsage[]} rows */
  function render(rows) {
    const { total, input, output, calls, missing, unclassified } = summarize(rows);
    /** @type {[string, number][]} */
    const metrics = [
      ['Total tokens', total],
      ['Input tokens', input],
      ['Output tokens', output],
      ['Model calls', calls],
    ];
    $('.metrics').innerHTML = metrics
      .map(([label, value]) => `<div>${label}<strong>${number(value)}</strong></div>`)
      .join('');
    $('.billing-note').textContent = [
      unclassified ? number(unclassified) + ' tokens have no input/output breakdown.' : '',
      missing ? number(missing) + ' responses had no usage report.' : '',
      !total ? 'No tokens reported for this period.' : '',
    ]
      .filter(Boolean)
      .join(' ');
    renderChart($('.bars'), rows);
    $('.usage tbody').innerHTML = billingTable(rows);
    $('.extra').hidden = !unclassified;
  }
  /** @param {AbortSignal} signal */
  async function load(signal) {
    const rows = await api.getUsage(activeRange, signal);
    if (!signal.aborted) render(rows);
  }
  return { load, period: () => activeRange };
}
