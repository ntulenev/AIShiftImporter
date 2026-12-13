import { icon } from '../shared/icons.js';
import { esc, badge, method, stamp } from '../shared/format.js';

import { bindSelectors } from '../shared/dom.js';
import { processingTimeline } from './processing-timeline.js';

/**
 * @param {HTMLDialogElement} detail
 * @param {import('../api/contracts.js').ImportResponse} job
 * @param {string} source
 * @param {(day:string)=>void} jump
 */
export function renderDetail(detail, job, source, jump) {
  const { one: $ } = bindSelectors(detail);
  const review = job.pending;
  const published = job.status === 'ok' && job.rows.length > 0;
  detail.innerHTML = `
    <div class="dialogtitle"><h2>${review ? 'Review import' : 'Import details'}</h2>
      <button class="icon close" aria-label="Close">${icon('close')}</button>
    </div>
    <div class="body">
      <div class="filetitle"><strong>${icon('file')}${esc(job.name)}</strong>${badge(job.stage)}</div>
      <p class="meta">${stamp(job.createdAt)} · ${method(job.method)} · ${job.count} published</p>
      <code class="id">${esc(job.id)}</code>
      ${job.issue ? '<div class="issue">' + esc(job.issue) + '</div>' : ''}
      ${job.status === 'in_progress' ? '<p class="loader">Processing file…</p>' : ''}
      <div class="source">${
        job.sourceExpired
          ? '<span>Original file expired</span>'
          : `<a href="${source}" download>${icon('download')}Download original</a>`
      }
        ${published ? '<button id="jump">View schedule ' + icon('next') + '</button>' : ''}</div>
      ${review ? '<div id="preview"></div><form id="fix"></form>' : ''}
      ${processingTimeline(job.trace)}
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
}
