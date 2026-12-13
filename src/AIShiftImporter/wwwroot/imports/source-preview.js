import { bindSelectors } from '../shared/dom.js';

const previewLimit = 8000;

/**
 * @param {HTMLPreElement} pre
 * @param {() => Promise<string>} read
 */
async function loadPreview(pre, read) {
  try {
    const text = await read();
    pre.textContent = text.slice(0, previewLimit) + (text.length > previewLimit ? '…' : '');
  } catch {
    pre.textContent = 'Preview unavailable';
  }
}

/**
 * @param {HTMLDialogElement} detail
 * @param {import('../api/contracts.js').ImportResponse} job
 * @param {import('../api/imports-api.js').ImportsApi} imports
 * @param {AbortSignal} signal
 */
export function showSource(detail, job, imports, signal) {
  const { one: $ } = bindSelectors(detail);
  const preview = $('#preview');
  if (/\.(txt|csv)$/i.test(job.name)) {
    const pre = detail.ownerDocument.createElement('pre');
    preview.append(pre);
    void loadPreview(pre, () => imports.preview(job.id, signal));
  } else if (/\.(png|jpe?g)$/i.test(job.name)) {
    preview.innerHTML = `<img alt="Original schedule" src="${imports.sourceUrl(job.id)}">`;
  }
}
