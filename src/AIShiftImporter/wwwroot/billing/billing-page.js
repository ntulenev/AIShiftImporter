import { bindSelectors } from '../shared/dom.js';

/** @import { DailyUsage } from '../api/contracts.js' */
const format = new Intl.NumberFormat('en-US');
const date = new Intl.DateTimeFormat('en-US', { month: 'short', day: 'numeric', timeZone: 'UTC' });
/** @param {string} value */
const day = (value) => date.format(new Date(value + 'T00:00:00Z'));
/** @param {number} value */
const number = (value) => format.format(value);
/** @param {Date} value */
const iso = (value) => value.toISOString().slice(0, 10);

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
    const end = new Date();
    const start = new Date(end);
    start.setUTCDate(end.getUTCDate() - size + 1);
    from.value = iso(start);
    to.value = iso(end);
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
    const days = (to.valueAsNumber - from.valueAsNumber) / 86400000 + 1;
    if (days < 1 || days > 366) {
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
    /** @param {Exclude<keyof DailyUsage, 'day'>} key */
    const sum = (key) => rows.reduce((total, row) => total + row[key], 0);
    const total = sum('total');
    const missing = sum('missing');
    const unclassified = total - sum('input') - sum('output');
    const peak = Math.max(1, ...rows.map((row) => row.total));
    const unit = Math.max(1, 10 ** (Math.floor(Math.log10(peak)) - 1));
    const step = Math.ceil(peak / (4 * unit)) * unit;
    const max = step * 4;
    /** @type {[string, number][]} */
    const metrics = [
      ['Total tokens', total],
      ['Input tokens', sum('input')],
      ['Output tokens', sum('output')],
      ['Model calls', sum('calls')],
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
    const width = Math.max(500, rows.length * 15);
    const interval = Math.max(1, Math.ceil(rows.length / 9));
    $('.bars').style.minWidth = width + 'px';
    $('.bars').innerHTML = rows
      .map((row, index) => {
        const label = day(row.day);
        const unsplit = row.total - row.input - row.output;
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
    for (let i = 0; i <= 4; i++) {
      const tick = document.createElement('span');
      tick.className = 'tick';
      tick.style.bottom = i * 25 + '%';
      tick.textContent = number(i * step);
      $('.bars').append(tick);
    }
    $('.usage tbody').innerHTML = rows
      .slice()
      .reverse()
      .map(
        (row) => `<tr>
      <th>${day(row.day)}, ${row.day.slice(0, 4)}</th><td>${number(row.imports)}</td>
      <td>${number(row.calls)}</td><td>${number(row.input)}</td>
      <td>${number(row.output)}</td><td><strong>${number(row.total)}</strong></td></tr>`,
      )
      .join('');
    $('.extra').hidden = !unclassified;
  }
  /** @param {AbortSignal} signal */
  async function load(signal) {
    const rows = await api.getUsage(activeRange, signal);
    if (!signal.aborted) render(rows);
  }
  return { load, render, period: () => activeRange };
}
