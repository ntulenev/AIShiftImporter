import { bindSelectors, message } from '../shared/dom.js';

/** @import { ImportsApi } from '../api/imports-api.js' */
/**
 * @param {Document} document
 * @param {ImportsApi} imports
 * @param {()=>Promise<void>} refresh
 * @param {(id:string)=>Promise<void>} open
 * @param {AbortSignal} lifetime
 */
export function bindUpload(document, imports, refresh, open, lifetime) {
  const { one: $ } = bindSelectors(document);
  const uploader = (/** @type {HTMLDialogElement} */ ($('#uploader')));
  const form = (/** @type {HTMLFormElement} */ ($('#send')));
  const picker = /** @type {HTMLInputElement} */ ($('#send input[type=file]'));
  const submit = /** @type {HTMLButtonElement} */ ($('#send .primary'));
  let session = 0;
  const showSelection = () =>
    ($('#drop strong').textContent = picker.files?.[0]?.name || 'Choose a file or drop it here');
  picker.onchange = showSelection;
  $('#upload').onclick = () => {
    session++;
    submit.disabled = false;
    form.reset();
    showSelection();
    $('#send .problem').textContent = '';
    uploader.showModal();
  };
  form.onsubmit = async (event) => {
    event.preventDefault();
    const file = picker.files?.[0];
    if (!file || submit.disabled) return;
    const current = session;
    const isCurrent = () => current === session && uploader.open && !lifetime.aborted;
    submit.disabled = true;
    try {
      const result = await imports.upload(file);
      if (isCurrent()) {
        uploader.close();
        await open(result.id);
      }
      if (!lifetime.aborted) void refresh();
    } catch (e) {
      if (isCurrent()) $('#send .problem').textContent = message(e);
    } finally {
      if (isCurrent()) submit.disabled = false;
    }
  };
  imports.settings(lifetime)
    .then(
      (settings) =>
        ($('#notice').textContent = settings.aiEnabled
          ? 'Known CSV files stay local. Other documents are sent to OpenAI for extraction.'
          : 'AI is off. Files outside the standard CSV format go to manual review.'),
    )
    .catch(() => {});
  return () => uploader.open;
}
