import { bindSelectors } from '../shared/dom.js';
import { icon } from '../shared/icons.js';
import { esc } from '../shared/format.js';
import { dateKey } from './schedule-model.js';

/** @import { WeeklySchedule, ShiftSlot } from './schedule-model.js' */
/** @param {Date} date @param {Intl.DateTimeFormatOptions} options */
const local = (date, options) => date.toLocaleDateString('en-US', options);

const displayPeriod = new Intl.DateTimeFormat('en-US', { month: 'long', day: 'numeric', year: 'numeric' });
/** @param {string} value */
const time = (value) => value.slice(11, 16);
/** @param {ShiftSlot} shift */
function slot(shift) {
  const { overnight, kind } = shift;
  const label = time(shift.start) + '–' + time(shift.end);
  return `<button class="slot ${kind}" data-id="${shift.importId}" title="Open source import">
    ${icon({ day: 'sun', evening: 'sunset', night: 'moon' }[kind])}<span>${label}</span>${overnight ? '<sup>+1</sup>' : ''}</button>`;
}

/** @param {Document} document */
export function createScheduleView(document) {
  const { one: $ } = bindSelectors(document);
  const dateInput = /** @type {HTMLInputElement} */ ($('#date'));

  /** @param {WeeklySchedule} model */
  function render(model) {
    const { days, employees, hasStarts, totalHours, totalShifts } = model;
    const today = dateKey(new Date());
    $('#period span').textContent = displayPeriod.formatRange(days[0].date, days[6].date);
    dateInput.value = days[0].key;
    $('#subtitle').textContent =
      `${employees.length} employees   ·   ${totalShifts} shifts   ·   ${totalHours} scheduled hours`;
    const headers = days.map(({ date, key }) =>
      `<th class="${key === today ? 'current' : ''}">${local(date, { weekday: 'short' })} <b>${date.getDate()}</b></th>`,
    );
    const rows = employees.map((e) => {
      const initials = e.name
        .split(' ')
        .map((word) => word[0])
        .slice(0, 2)
        .join('');
      const cells = e.cells.map((matches, index) => {
        return `<td class="${days[index].key === today ? 'current' : ''}">${matches.map(slot).join('') || '<span class="off">–</span>'}</td>`;
      });
      return `<tr><th scope="row"><div class="person"><strong class="avatar tone${e.index % 6}">${esc(initials)}</strong>
        <div>${esc(e.name)}<small>${esc(e.id)} · ${esc(e.team)}</small></div></div></th>${cells.join('')}<td>${e.hours}h</td></tr>`;
    });
    const totals = days.map((day) => `<td>${day.count}</td>`).join('');
    $('.week').innerHTML = `<thead><tr><th>Employee</th>${headers.join('')}<th>Hours</th></tr></thead>
      <tbody>${rows.join('') || '<tr><td class="empty" colspan="9">No matching employees</td></tr>'}</tbody>
      <tfoot><tr><th>Shifts per day</th>${totals}<td>${totalHours}h</td></tr></tfoot>`;
    if (!hasStarts && !document.querySelector('#week-empty')) {
      const empty = document.createElement('p');
      empty.id = 'week-empty';
      empty.textContent = 'No shifts start this week. Choose another week or import a file.';
      $('.week').before(empty);
    }
    if (hasStarts) document.querySelector('#week-empty')?.remove();
  }

  return { render };
}
