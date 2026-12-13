import { bindSelectors } from '../shared/dom.js';
import { icon } from '../shared/icons.js';
import { esc } from '../shared/format.js';

/** @import { Schedule, Shift } from '../api/contracts.js' */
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

/** @param {Document} document @param {()=>void} refresh @param {import('../api/schedule-api.js').ScheduleApi} api */
export function createSchedulePage(document, refresh, api) {
  const { one: $ } = bindSelectors(document);
  let start = monday(new Date());
  /** @type {Schedule|undefined} */
  let data;
  const teamSelect = /** @type {HTMLSelectElement} */ ($('#team'));
  const queryInput = /** @type {HTMLInputElement} */ ($('#query'));
  const dateInput = /** @type {HTMLInputElement} */ ($('#date'));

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

  return {
    /** @param {AbortSignal} signal */
    getWeek: (signal) => api.getWeek(dateKey(start), signal),
    /** @param {string} day */
    jump(day) {
      start = monday(new Date(day + 'T12:00:00'));
      teamSelect.value = '';
      queryInput.value = '';
    },
    /** @param {AbortSignal} signal */
    async load(signal) {
      const calendar = await api.getWeek(dateKey(start), signal);
      if (signal.aborted) return;
      data = calendar;
      const team = teamSelect.value;
      const teams = [...new Set(data.employees.map((e) => e.team))].sort();
      teamSelect.innerHTML =
        '<option value="">All teams</option>' + teams.map((t) => `<option>${esc(t)}</option>`).join('');
      if (teams.includes(team)) teamSelect.value = team;
      showCalendar();
      return calendar.pending;
    },
  };
}
