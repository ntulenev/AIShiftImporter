import { icon } from './icons.js';
const types = {
  Imported: 'Imported',
  Pending: 'Needs review',
  Processing: 'Processing',
  Failed: 'Failed',
  Rejected: 'Rejected',
};
/** @type {Record<string, string>} */
const methods = {
  csv: 'CSV reader',
  agent: 'AI agent',
  manual: 'Manual',
  worker: 'Worker',
  file: 'File reader',
};

/** @param {unknown} val */
export const esc = (val) =>
  String(val ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
/** @param {import('../api/contracts.js').Stage} stage */
export const badge = (stage) => `<span class="badge ${esc(stage)}">${esc(types[stage])}</span>`;
/** @param {string} name */
export const method = (name) => `${name === 'agent' ? icon('spark') : ''}${methods[name] || 'Queued'}`;
/** @param {string} date */
export const stamp = (date) =>
  new Date(date).toLocaleString('en-US', {
    month: 'short',
    day: 'numeric',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    hourCycle: 'h23',
  });
