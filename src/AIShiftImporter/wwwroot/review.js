import { icon } from './icons.js';
import { esc, badge, method, stamp } from './format.js';

import { bindSelectors, message } from './shared/dom.js';

/** @import { Draft, Employee, ImportResponse } from './api/contracts.js' */
/**
 * @param {Partial<Draft>} row
 * @param {Employee[]} staff
 */
const rowMarkup = (row, staff) => {
  const unknown = row.employeeId && !staff.some((e) => e.id === row.employeeId);
  const options = staff
    .map(
      (e) => `<option value="${esc(e.id)}" ${row.employeeId === e.id ? 'selected' : ''}>
    ${esc(e.id)} · ${esc(e.name)}</option>`,
    )
    .join('');
  return `<div class="editrow">
    <select required aria-label="Employee" class="${unknown ? 'invalid' : ''}">
      <option value="">${unknown ? esc(row.employeeId) + ' · Unknown' : 'Select employee'}</option>${options}
    </select>
    <input required type="date" aria-label="Shift date" value="${esc(row.date)}">
    <input required type="time" aria-label="Start time" value="${esc(row.start)}">
    <input required type="time" aria-label="End time" value="${esc(row.end)}">
    <button class="icon remove" type="button" aria-label="Remove shift">${icon('close')}</button>
  </div>`;
};

const previewLimit = 8000;

/**
 * @param {HTMLPreElement} pre
 * @param {string} source
 * @param {typeof fetch} fetch
 */
async function loadPreview(pre, source, fetch) {
  try {
    const response = await fetch(source);
    if (!response.ok) throw new Error('Preview unavailable');
    const text = await response.text();
    pre.textContent = text.slice(0, previewLimit) + (text.length > previewLimit ? '…' : '');
  } catch {
    pre.textContent = 'Preview unavailable';
  }
}

/**
 * @param {{detail:HTMLDialogElement, job:ImportResponse, employees:Employee[], fetch:typeof fetch,
 *   request:(url:string, options:RequestInit)=>Promise<unknown>, confirm:(message:string)=>boolean,
 *   isCurrent:()=>boolean, toast:(message:string)=>void, refresh:()=>void, jump:(day:string)=>void}} options
 */
export function renderDetail({ detail, job, employees, request, fetch, confirm, isCurrent, toast, refresh, jump }) {
  const { one: $ } = bindSelectors(detail);
  const url = '/api/imports/' + job.id;
  const source = url + '/source';
  const review = job.pending;
  const published = job.status === 'ok';
  const steps = job.trace
    .map((item) => `<li><strong>${esc(item.action)}</strong><p>${esc(item.detail)}</p></li>`)
    .join('');
  detail.innerHTML = `
    <div class="dialogtitle"><h2>${review ? 'Review import' : 'Import details'}</h2>
      <button class="icon close" aria-label="Close">${icon('close')}</button>
    </div>
    <div class="body">
      <div class="filetitle"><strong>${icon('file')}${esc(job.name)}</strong>${badge(job.stage)}</div>
      <p class="meta">${stamp(job.createdAt)} · ${method(job.method)} · ${job.count} published</p>
      <code class="id">${job.id}</code>
      ${job.issue ? '<div class="issue">' + esc(job.issue) + '</div>' : ''}
      ${job.status === 'in_progress' ? '<p class="loader">Processing file…</p>' : ''}
      <div class="source"><a href="${source}" download>${icon('download')}Download original</a>
        ${published ? '<button id="jump">View schedule ' + icon('next') + '</button>' : ''}</div>
      ${
        review
          ? `<div id="preview"></div>
        <form id="fix"><h3>Shift corrections</h3>
          <div class="scroll"><div class="editor">
            <div class="editrow labels"><b>Employee</b><b>Start date</b><b>Start</b><b>End</b></div>
            <div id="rows">${(job.rows.length ? job.rows : [{}]).map((row) => rowMarkup(row, employees)).join('')}</div>
          </div></div>
          <button type="button" id="add">${icon('plus')}Add shift</button>
          <p>Submit the full schedule. An earlier end time means the shift ends the next day.</p>
        </form>`
          : ''
      }
      ${steps ? '<h3>Processing timeline</h3><ol>' + steps + '</ol>' : ''}
      ${
        published
          ? `<h3>Published shifts</h3><div class="scroll"><table class="published">
        <thead><tr><th>Employee</th><th>Date</th><th>Start</th><th>End</th></tr></thead>
        <tbody>${job.rows
          .map(
            (r) => `<tr><td>${esc(r.employeeId)}</td><td>${esc(r.date)}</td><td>${esc(r.start)}</td>
          <td>${esc(r.end)}${r.end < r.start ? ' +1' : ''}</td></tr>`,
          )
          .join('')}</tbody></table></div>`
          : ''
      }
    </div>
    ${
      review
        ? `<div class="resolution">
      <p role="alert" class="problem"></p>
      <div class="actions"><button id="reject">Reject file</button>
        <button form="fix" class="primary">${icon('check')}Approve & publish</button></div>
    </div>`
        : ''
    }`;
  if (published)
    $('#jump').onclick = () => {
      detail.close();
      jump(job.rows[0].date);
    };
  if (!review) return;
  const preview = $('#preview');
  if (/\.(txt|csv)$/i.test(job.name)) {
    const pre = detail.ownerDocument.createElement('pre');
    preview.append(pre);
    void loadPreview(pre, source, fetch);
  } else if (/\.(png|jpe?g)$/i.test(job.name)) {
    preview.innerHTML = `<img alt="Original schedule" src="${source}">`;
  }
  $('#add').onclick = () => $('#rows').insertAdjacentHTML('beforeend', rowMarkup({}, employees));
  $('#rows').onchange = (e) => {
    if (e.target instanceof Element) e.target.classList.remove('invalid');
  };
  $('#rows').onclick = (e) => {
    if (e.target instanceof Element && e.target.closest('.remove')) e.target.closest('.editrow')?.remove();
  };
  /** @param {boolean} reject */
  async function submit(reject) {
    const rows = [...detail.querySelectorAll('#rows .editrow')].map((div) => {
      const [employeeId, date, start, end] = [...div.querySelectorAll('input,select')].map((el) => /** @type {HTMLInputElement|HTMLSelectElement} */ (el).value);
      return { employeeId, date, start, end };
    });
    if (reject && !confirm('Reject this file without publishing any shifts?')) return;
    const buttons = /** @type {HTMLButtonElement[]} */ ( [...detail.querySelectorAll('.actions button')]);
    buttons.forEach((b) => (b.disabled = true));
    try {
      await request(url + '/review', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ reject, rows }),
      });
      if (isCurrent()) {
        detail.close();
        toast(reject ? 'File rejected' : 'Schedule published');
      }
      refresh();
    } catch (e) {
      if (!isCurrent()) return;
      $('.problem').textContent = message(e);
      buttons.forEach((b) => (b.disabled = false));
    }
  }
  $('#fix').onsubmit = (e) => {
    e.preventDefault();
    submit(false);
  };
  $('#reject').onclick = () => submit(true);
}
