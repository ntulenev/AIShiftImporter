import { bindSelectors, message } from '../shared/dom.js';
import { createReadScope, createTimer } from '../shared/polling.js';
import { createReviewController } from './review-controller.js';
import { createReviewEditor } from './review-editor.js';
import { showSource } from './source-preview.js';
import { renderDetail } from './import-details.js';

/** @import { ImportsApi } from '../api/imports-api.js' */
/**
 * @param {{document:Document, window:Window, imports:ImportsApi, toast:(message:string)=>void,
 *   employees:(signal:AbortSignal)=>Promise<import('../api/contracts.js').Employee[]>, refresh:()=>void, jump:(day:string)=>void}} options
 */
export function createImportController({ document, window, imports, toast, employees, refresh, jump }) {
  const { one: $ } = bindSelectors(document);
  const detail = (/** @type {HTMLDialogElement} */ ($('#detail')));
  const bindReview = createReviewController({ imports, toast, refresh, confirm: (text) => window.confirm(text) });
  const reads = createReadScope();
  const poll = createTimer(1500);

  function cancel() {
    poll.cancel();
    reads.cancel();
    if (detail.open) detail.close();
  }

  /** @param {string} id */
  function open(id) {
    poll.cancel();
    const signal = reads.begin();
    const isCurrent = () => !signal.aborted && detail.open;

    async function read(polling = false) {
      let retry = polling;
      try {
        const job = await imports.getDetails(id, signal);
        if (signal.aborted || (polling && !detail.open)) return;
        const staff = job.pending ? await employees(signal) : [];
        if (signal.aborted) return;
        retry = job.status === 'in_progress';
        renderDetail(detail, job, imports.sourceUrl(id), jump);
        if (job.pending) {
          showSource(detail, job, imports, signal);
          const readRows = createReviewEditor(detail, job.rows, staff);
          bindReview(detail, id, readRows, isCurrent);
        }
        if (!detail.open) detail.showModal();
        if (polling) refresh();
      } catch (e) {
        if (!signal.aborted) toast(message(e));
      } finally {
        if (retry && isCurrent()) poll.schedule(() => read(true));
      }
    }
    return read();
  }

  detail.onclose = () => {
    if (!detail.open) cancel();
  };
  return { open, cancel, isOpen: () => detail.open };
}
