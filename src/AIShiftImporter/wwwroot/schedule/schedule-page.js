import { bindSelectors } from '../shared/dom.js';
import { esc } from '../shared/format.js';
import { createScheduleView } from './schedule-view.js';
import { dateKey, monday, addDays, createWeeklySchedule } from './schedule-model.js';

/** @import { Schedule } from '../api/contracts.js' */
/** @param {Document} document @param {()=>void} refresh @param {import('../api/schedule-api.js').ScheduleApi} api */
export function createSchedulePage(document, refresh, api) {
  const { one: $ } = bindSelectors(document);
  let start = monday(new Date());
  let displayed = start;
  /** @type {Schedule|undefined} */
  let data;
  const teamSelect = /** @type {HTMLSelectElement} */ ($('#team'));
  const queryInput = /** @type {HTMLInputElement} */ ($('#query'));
  const dateInput = /** @type {HTMLInputElement} */ ($('#date'));

  const view = createScheduleView(document);

  function showCalendar() {
    if (!data) return;
    view.render(createWeeklySchedule(data, displayed, { team: teamSelect.value, query: queryInput.value }));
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
      displayed = start;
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
