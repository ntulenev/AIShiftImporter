import { esc, badge, method, stamp } from './format.js';
import { icon } from './icons.js';
import { renderDetail } from './review.js';
import { createBilling } from './billing.js';

import { bindSelectors, message } from './shared/dom.js';

/** @import { Schedule, Shift, ImportResponse } from './api/contracts.js' */
const labels = {
  schedule: 'Schedule',
  review: 'Review queue',
  history: 'Import history',
  billing: 'Billing',
};
const api = '/api/imports';
const pageSize = 50;
/** @param {Date} date */
const dateKey = (date) =>
  [date.getFullYear(), date.getMonth() + 1, date.getDate()].map((n) => String(n).padStart(2, '0')).join('-');
/** @param {Date} date @param {number} n */
const addDays = (date, n) => new Date(date.getFullYear(), date.getMonth(), date.getDate() + n, 12);
/** @param {Date} date */
const monday = (date) => addDays(date, -((date.getDay() + 6) % 7));
/** @param {Date} date @param {Intl.DateTimeFormatOptions} options */
const local = (date, options) => date.toLocaleDateString('en-US', options);

const displayPeriod = new Intl.DateTimeFormat('en-US', { month: 'long', day: 'numeric', year: 'numeric' });
/** @param {string} value */
const time = (value) => value.slice(11, 16);
/** @param {Shift} s */
const hours = (s) => (Date.parse(s.end + 'Z') - Date.parse(s.start + 'Z')) / 3600000;
/** @param {Shift[]} shifts */
const duration = (shifts) => Number(shifts.reduce((sum, s) => sum + hours(s), 0).toFixed(1));
/** @param {Shift} shift */
function slot(shift) {
  const overnight = shift.end.slice(0, 10) !== shift.start.slice(0, 10);
  const hour = Number(shift.start.slice(11, 13));
  const kind = overnight || hour >= 20 || hour < 5 ? 'night' : hour >= 13 ? 'evening' : 'day';
  const label = time(shift.start) + '–' + time(shift.end);
  return `<button class="slot ${kind}" data-id="${shift.importId}" title="Open source import">
    ${icon({ day: 'sun', evening: 'sunset', night: 'moon' }[kind])}<span>${label}</span>${overnight ? '<sup>+1</sup>' : ''}</button>`;
}

/** @param {{document:Document, window:Window, fetch:typeof fetch}} options */
export function createWorkspace({ document, window, fetch }) {
  const { one: $, all } = bindSelectors(document);
  for (const mark of all('[data-icon]')) mark.outerHTML = icon(mark.dataset.icon ?? '');
  /** @type {keyof typeof labels} */
  let page;
  /** @type {Schedule|undefined} */
  let data;
  /** @type {number|undefined} */
  let toastTimer;
  let
    start = monday(new Date()),
    offset = 0,
    generation = 0,
    detailGeneration = 0;
  const billing = createBilling(document, refresh);
  const detail = (/** @type {HTMLDialogElement} */ ($('#detail')));
  const uploader = (/** @type {HTMLDialogElement} */ ($('#uploader')));
  const form = (/** @type {HTMLFormElement} */ ($('#send')));
  const picker = /** @type {HTMLInputElement} */ ($('#send input[type=file]'));
  const teamSelect = /** @type {HTMLSelectElement} */ ($('#team'));
  const queryInput = /** @type {HTMLInputElement} */ ($('#query'));
  const dateInput = /** @type {HTMLInputElement} */ ($('#date'));

  /** @param {string} url @param {RequestInit} [options] */
  async function request(url, options) {
    const response = await fetch(url, options);
    if (response.status === 204) return;
    const body = await response.json().catch(() => null);
    if (!response.ok)
      throw new Error(typeof body === 'string' ? body : body?.title || 'Request failed. Please try again.');
    return body;
  }

  /** @param {string} message */
  function toast(message) {
    clearTimeout(toastTimer);
    $('#toast').textContent = message;
    $('#toast').hidden = false;
    toastTimer = setTimeout(() => ($('#toast').hidden = true), 4000);
  }

  function showCalendar() {
    if (!data) return;
    const { employees } = data;
    const days = Array.from({ length: 7 }, (_, i) => addDays(start, i));
    const today = dateKey(new Date());
    const team = teamSelect.value;
    const query = queryInput.value.toLowerCase().trim();
    const staff = data.employees.filter(
      (e) => (!team || e.team === team) && (e.name + ' ' + e.id).toLowerCase().includes(query),
    );
    const visible = data.shifts.filter(
      (s) => s.start.slice(0, 10) >= dateKey(start) && staff.some((e) => e.id === s.employeeId),
    );
    $('#period span').textContent = displayPeriod.formatRange(start, days[6]);
    dateInput.value = dateKey(start);
    $('#subtitle').textContent =
      `${staff.length} employees   ·   ${visible.length} shifts   ·   ${duration(visible)} scheduled hours`;
    const headers = days.map(
      (d) =>
        `<th class="${dateKey(d) === today ? 'current' : ''}">${local(d, { weekday: 'short' })} <b>${d.getDate()}</b></th>`,
    );
    const rows = staff.map((e) => {
      const shifts = visible.filter((s) => s.employeeId === e.id);
      const initials = e.name
        .split(' ')
        .map((word) => word[0])
        .slice(0, 2)
        .join('');
      const cells = days.map((d) => {
        const matches = shifts.filter((s) => s.start.startsWith(dateKey(d)));
        return `<td class="${dateKey(d) === today ? 'current' : ''}">${matches.map(slot).join('') || '<span class="off">–</span>'}</td>`;
      });
      return `<tr><th scope="row"><div class="person"><strong class="avatar tone${employees.indexOf(e) % 6}">${esc(initials)}</strong>
        <div>${esc(e.name)}<small>${esc(e.id)} · ${esc(e.team)}</small></div></div></th>${cells.join('')}<td>${duration(shifts)}h</td></tr>`;
    });
    const totals = days
      .map((d) => `<td>${visible.filter((s) => s.start.startsWith(dateKey(d))).length}</td>`)
      .join('');
    $('.week').innerHTML = `<thead><tr><th>Employee</th>${headers.join('')}<th>Hours</th></tr></thead>
      <tbody>${rows.join('') || '<tr><td class="empty" colspan="9">No matching employees</td></tr>'}</tbody>
      <tfoot><tr><th>Shifts per day</th>${totals}<td>${duration(visible)}h</td></tr></tfoot>`;
    const hasStarts = data.shifts.some((s) => s.start.slice(0, 10) >= dateKey(start));
    if (!hasStarts && !document.querySelector('#week-empty')) {
      const empty = document.createElement('p');
      empty.id = 'week-empty';
      empty.textContent = 'No shifts start this week. Choose another week or import a file.';
      $('.week').before(empty);
    }
    if (hasStarts) document.querySelector('#week-empty')?.remove();
  }

  /** @param {ImportResponse[]} jobs */
  function showImports(jobs) {
    $('.files tbody').innerHTML =
      jobs
        .map(
          (job) => `<tr data-id="${job.id}">
      <td><button class="filename"><span>${icon('file')}</span>${esc(job.name)}</button>
        ${page === 'review' ? '<small>' + esc(job.issue) + '</small>' : ''}</td>
      <td>${stamp(job.createdAt)}</td><td>${method(job.method)}</td><td>${job.count}</td>
      <td>${badge(job.stage)}</td><td>${icon('next')}</td></tr>`,
        )
        .join('') ||
      `<tr><td colspan="6" class="empty">${offset ? 'No more imports' : page === 'review' ? 'All caught up. No files need review.' : 'No imports yet. Import a file to get started.'}</td></tr>`;
    $('.pagination').hidden = !offset && jobs.length < pageSize;
    $('.pagination span').textContent = 'Page ' + (offset / pageSize + 1);
    (/** @type {HTMLButtonElement} */ ($('#prev'))).disabled = !offset;
    (/** @type {HTMLButtonElement} */ ($('#next'))).disabled = jobs.length < pageSize;
  }

  async function refresh() {
    const current = ++generation;
    try {
      const [calendar, jobs] = await Promise.all([
        request('/api/schedule?from=' + dateKey(start)),
        page === 'billing'
          ? request(billing.url())
          : page === 'schedule'
            ? null
            : request(api + '?offset=' + offset + '&pending=' + (page === 'review')),
      ]);
      if (current !== generation) return;
      data = /** @type {Schedule} */ (calendar);
      $('#pending').textContent = String(calendar.pending);
      $('#pending').hidden = !calendar.pending;
      const team = teamSelect.value;
      const teams = [...new Set(data.employees.map((e) => e.team))].sort();
      teamSelect.innerHTML =
        '<option value="">All teams</option>' + teams.map((t) => `<option>${esc(t)}</option>`).join('');
      if (teams.includes(team)) teamSelect.value = team;
      if (page === 'billing') billing.render(jobs);
      else if (jobs) showImports(jobs);
      else showCalendar();
      $('#connection').textContent = 'Connected';
      $('#connection').className = 'online';
      $('#error').hidden = true;
    } catch (e) {
      if (current !== generation) return;
      $('#error').textContent = message(e);
      $('#error').hidden = false;
      $('#connection').textContent = 'Offline';
      $('#connection').className = '';
    }
  }

  function navigate() {
    const hash = window.location.hash.slice(1);
    page = Object.hasOwn(labels, hash) ? /** @type {keyof typeof labels} */ (hash) : 'schedule';
    offset = 0;
    for (const a of all('nav a')) a.classList.toggle('active', a.dataset.page === page);
    $('#schedule').hidden = page !== 'schedule';
    $('#imports').hidden = !['review', 'history'].includes(page);
    $('#billing').hidden = page !== 'billing';
    $('#crumb').textContent = labels[page];
    $('h1').textContent = page === 'schedule' ? 'Shift schedule' : labels[page];
    $('#subtitle').textContent =
      page === 'billing'
        ? 'Model usage across all import attempts, grouped by UTC day.'
        : page === 'review'
          ? 'Resolve incomplete or conflicting shifts before publication.'
          : page === 'history'
            ? 'Inspect uploads, verification steps and decisions.'
            : '';
    document.title = labels[page] + ' · AIShiftImporter';
    refresh();
  }

  /** @param {string} id */
  async function open(id) {
    const current = ++detailGeneration;
    const isCurrent = () => current === detailGeneration;
    try {
      const job = await request(api + '/' + id);
      if (!isCurrent()) return;
      renderDetail({
        detail,
        job,
        employees: data?.employees || [],
        fetch,
        confirm: (message) => window.confirm(message),
        isCurrent,
        request,
        toast,
        refresh,
        jump: (day) => {
          start = monday(new Date(day + 'T12:00:00'));
          teamSelect.value = '';
          queryInput.value = '';
          window.location.hash = 'schedule';
          refresh();
        },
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

  window.addEventListener('hashchange', navigate);
  detail.onclose = () => {
    detailGeneration++;
  };
  document.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return;
    const id = event.target.closest('[data-id]')?.getAttribute('data-id');
    if (id) open(id);
    if (event.target.closest('.close')) event.target.closest('dialog')?.close();
  });
  dateInput.onchange = () => {
    if (dateInput.value) {
      start = monday(new Date(dateInput.value + 'T12:00:00'));
      refresh();
    }
  };
  $('#today').onclick = () => {
    start = monday(new Date());
    refresh();
  };
  $('#back').onclick = () => {
    start = addDays(start, -7);
    refresh();
  };
  $('#forward').onclick = () => {
    start = addDays(start, 7);
    refresh();
  };
  teamSelect.onchange = showCalendar;
  queryInput.oninput = showCalendar;
  (/** @type {HTMLButtonElement} */ ($('#prev'))).onclick = () => {
    offset -= pageSize;
    refresh();
  };
  (/** @type {HTMLButtonElement} */ ($('#next'))).onclick = () => {
    offset += pageSize;
    refresh();
  };
  $('#refresh').onclick = () => {
    refresh();
    $('#refresh svg').animate([{ transform: 'rotate(360deg)' }], 400);
  };
  $('#guide').onclick = () => (/** @type {HTMLDialogElement} */ ($('#help'))).showModal();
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
      const result = await request(api, { method: 'POST', body: new FormData(form) });
      uploader.close();
      await refresh();
      open(result.id);
    } catch (e) {
      $('#send .problem').textContent = message(e);
    } finally {
      (/** @type {HTMLButtonElement} */ ($('#send .primary'))).disabled = false;
    }
  };
  request('/api/settings')
    .then(
      (settings) =>
        ($('#notice').textContent = settings.aiEnabled
          ? 'Known CSV files stay local. Other documents are sent to OpenAI for extraction.'
          : 'AI is off. Files outside the standard CSV format go to manual review.'),
    )
    .catch(() => {});
  setInterval(() => {
    if (!document.hidden && !detail.open && !uploader.open) refresh();
  }, 15000);
  navigate();
}
