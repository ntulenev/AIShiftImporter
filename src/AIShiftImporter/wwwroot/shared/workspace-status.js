import { bindSelectors, message } from './dom.js';
import { pageSize } from '../api/imports-api.js';

/**
 * @param {Document} document
 * @param {import('../api/imports-api.js').ImportsApi} imports
 * @param {(signal:AbortSignal)=>Promise<import('../api/contracts.js').Schedule>} getWeek
 */
export function createWorkspaceStatus(document, imports, getWeek) {
  const { one: $ } = bindSelectors(document);
  const badge = $('#pending');
  const connection = $('#connection');
  const alert = $('#error');

  /** @param {AbortSignal} signal @param {number|undefined} known @param {boolean} fullReviewPage */
  async function updatePending(signal, known, fullReviewPage) {
    try {
      let count = known;
      if (count === undefined && !fullReviewPage) {
        const first = await imports.list(0, true, signal);
        if (first.length < pageSize) count = first.length;
      }
      // Only the schedule carries an exact count beyond the first page.
      if (count === undefined && !signal.aborted) count = (await getWeek(signal)).pending;
      if (signal.aborted) return;
      badge.textContent = String(count);
      badge.hidden = !count;
    } catch {
      if (!signal.aborted) badge.hidden = true;
    }
  }

  return {
    updatePending,
    connected() {
      connection.textContent = 'Connected';
      connection.className = 'online';
      alert.hidden = true;
    },
    /** @param {unknown} error */
    offline(error) {
      alert.textContent = message(error);
      alert.hidden = false;
      connection.textContent = 'Offline';
      connection.className = '';
    },
  };
}
