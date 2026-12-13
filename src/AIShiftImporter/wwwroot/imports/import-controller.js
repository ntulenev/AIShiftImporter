import { bindSelectors, message } from '../shared/dom.js';
import { renderDetail } from './import-details.js';

/** @import { ImportsApi } from '../api/imports-api.js' */
/**
 * @param {{document:Document, window:Window, imports:ImportsApi, toast:(message:string)=>void,
 *   employees:()=>import('../api/contracts.js').Employee[], refresh:()=>void, jump:(day:string)=>void}} options
 */
export function createImportController({ document, window, imports, toast, employees, refresh, jump }) {
  const { one: $ } = bindSelectors(document);
  const detail = (/** @type {HTMLDialogElement} */ ($('#detail')));
  let detailGeneration = 0;
  /** @param {string} id */
  async function open(id) {
    const current = ++detailGeneration;
    const isCurrent = () => current === detailGeneration;
    try {
      const job = await imports.getDetails(id);
      if (!isCurrent()) return;
      renderDetail({
        detail,
        job,
        employees: employees(),
        imports,
        confirm: (message) => window.confirm(message),
        isCurrent,
        toast,
        refresh,
        jump,
      });
      if (!detail.open) detail.showModal();
      if (job.status === 'in_progress')
        setTimeout(() => {
          if (isCurrent() && detail.open) {
            open(id);
            refresh();
          }
        }, 1500);
    } catch (e) {
      if (isCurrent()) toast(message(e));
    }
  }

  detail.onclose = () => {
    detailGeneration++;
  };
  return { open, isOpen: () => detail.open };
}
