import { bindSelectors, message } from '../shared/dom.js';

/** @import { ImportsApi } from '../api/imports-api.js' */
/**
 * @param {Document} document
 * @param {ImportsApi} imports
 * @param {()=>Promise<void>} refresh
 * @param {(id:string)=>void} open
 */
export function bindUpload(document, imports, refresh, open) {
  const { one: $ } = bindSelectors(document);
  const uploader = (/** @type {HTMLDialogElement} */ ($('#uploader')));
  const form = (/** @type {HTMLFormElement} */ ($('#send')));
  const picker = /** @type {HTMLInputElement} */ ($('#send input[type=file]'));
  const showSelection = () =>
    ($('#drop strong').textContent = picker.files?.[0]?.name || 'Choose a file or drop it here');
  picker.onchange = showSelection;
  $('#upload').onclick = () => {
    form.reset();
    showSelection();
    $('#send .problem').textContent = '';
    uploader.showModal();
  };
  form.onsubmit = async (event) => {
    event.preventDefault();
    (/** @type {HTMLButtonElement} */ ($('#send .primary'))).disabled = true;
    try {
      const file = picker.files?.[0];
      if (!file) return;
      const result = await imports.upload(file);
      uploader.close();
      await refresh();
      open(result.id);
    } catch (e) {
      $('#send .problem').textContent = message(e);
    } finally {
      (/** @type {HTMLButtonElement} */ ($('#send .primary'))).disabled = false;
    }
  };
  imports.settings()
    .then(
      (settings) =>
        ($('#notice').textContent = settings.aiEnabled
          ? 'Known CSV files stay local. Other documents are sent to OpenAI for extraction.'
          : 'AI is off. Files outside the standard CSV format go to manual review.'),
    )
    .catch(() => {});
  return () => uploader.open;
}
