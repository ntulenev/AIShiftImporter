import { bindSelectors, message } from '../shared/dom.js';

/**
 * @param {{imports:import('../api/imports-api.js').ImportsApi, confirm:(message:string)=>boolean,
 *   toast:(message:string)=>void, refresh:()=>void}} options
 */
export function createReviewController({ imports, confirm, toast, refresh }) {
  /**
   * @param {HTMLDialogElement} detail
   * @param {string} id
   * @param {()=>import('../api/contracts.js').Draft[]} readRows
   * @param {()=>boolean} isCurrent
   */
  return function bindReview(detail, id, readRows, isCurrent) {
    const { one: $ } = bindSelectors(detail);
    let submitting = false;
    /** @param {boolean} reject */
    async function submit(reject) {
      if (submitting) return;
      if (reject && !confirm('Reject this file without publishing any shifts?')) return;
      submitting = true;
      const buttons = /** @type {HTMLButtonElement[]} */ ( [...detail.querySelectorAll('.actions button')]);
      buttons.forEach((b) => (b.disabled = true));
      try {
        if (reject) await imports.reject(id);
        else await imports.approve(id, readRows());
        if (isCurrent()) {
          detail.close();
          toast(reject ? 'File rejected' : 'Schedule published');
        }
        refresh();
      } catch (e) {
        if (!isCurrent()) return;
        submitting = false;
        $('.problem').textContent = message(e);
        buttons.forEach((b) => (b.disabled = false));
      }
    }
    $('#fix').onsubmit = (e) => {
      e.preventDefault();
      submit(false);
    };
    $('#reject').onclick = () => submit(true);
  };
}
