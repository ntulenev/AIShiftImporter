import { bindSelectors } from '../shared/dom.js';
import { icon } from '../shared/icons.js';
import { esc, badge, method, stamp } from '../shared/format.js';

/** @import { ImportResponse } from '../api/contracts.js' */
const pageSize = 50;

/** @param {Document} document @param {()=>void} refresh */
export function createImportHistory(document, refresh) {
  const { one: $ } = bindSelectors(document);
  let offset = 0;
  /** @param {ImportResponse[]} jobs @param {boolean} pending */
  function showImports(jobs, pending) {
    $('.files tbody').innerHTML =
      jobs
        .map(
          (job) => `<tr data-id="${job.id}">
      <td><button class="filename"><span>${icon('file')}</span>${esc(job.name)}</button>
        ${pending ? '<small>' + esc(job.issue) + '</small>' : ''}</td>
      <td>${stamp(job.createdAt)}</td><td>${method(job.method)}</td><td>${job.count}</td>
      <td>${badge(job.stage)}</td><td>${icon('next')}</td></tr>`,
        )
        .join('') ||
      `<tr><td colspan="6" class="empty">${offset ? 'No more imports' : pending ? 'All caught up. No files need review.' : 'No imports yet. Import a file to get started.'}</td></tr>`;
    $('.pagination').hidden = !offset && jobs.length < pageSize;
    $('.pagination span').textContent = 'Page ' + (offset / pageSize + 1);
    (/** @type {HTMLButtonElement} */ ($('#prev'))).disabled = !offset;
    (/** @type {HTMLButtonElement} */ ($('#next'))).disabled = jobs.length < pageSize;
  }

  (/** @type {HTMLButtonElement} */ ($('#prev'))).onclick = () => {
    offset -= pageSize;
    refresh();
  };
  (/** @type {HTMLButtonElement} */ ($('#next'))).onclick = () => {
    offset += pageSize;
    refresh();
  };

  return { offset: () => offset, reset: () => { offset = 0; }, render: showImports };
}
