import { bindSelectors } from '../shared/dom.js';
import { icon } from '../shared/icons.js';
import { esc, badge, method, stamp } from '../shared/format.js';

/** @import { ImportResponse } from '../api/contracts.js' */
const pageSize = 50;

/** @param {Document} document @param {()=>void} refresh */
export function createImportHistory(document, refresh) {
  const { one: $ } = bindSelectors(document);
  const previous = /** @type {HTMLButtonElement} */ ($('#prev'));
  const next = /** @type {HTMLButtonElement} */ ($('#next'));
  let offset = 0;
  let displayed = 0;
  let hasNext = false;

  function restore() {
    offset = displayed;
    previous.disabled = !offset;
    next.disabled = !hasNext;
  }

  /** @param {number} delta */
  function move(delta) {
    if (offset !== displayed) return;
    offset += delta;
    previous.disabled = next.disabled = true;
    refresh();
  }
  previous.onclick = () => move(-pageSize);
  next.onclick = () => move(pageSize);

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
    displayed = offset;
    hasNext = jobs.length === pageSize;
    restore();
  }

  function reset() {
    displayed = 0;
    hasNext = false;
    restore();
    $('.files tbody').replaceChildren();
    $('.pagination').hidden = true;
  }

  return { offset: () => offset, reset, restore, render: showImports };
}
