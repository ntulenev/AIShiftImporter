import { bindSelectors } from '../shared/dom.js';
import { icon } from '../shared/icons.js';
import { esc } from '../shared/format.js';

/** @import { Draft, Employee } from '../api/contracts.js' */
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
    <select name="employeeId" required aria-label="Employee" class="${unknown ? 'invalid' : ''}">
      <option value="">${unknown ? esc(row.employeeId) + ' · Unknown' : 'Select employee'}</option>${options}
    </select>
    <input name="date" required type="date" aria-label="Shift date" value="${esc(row.date)}">
    <input name="start" required type="time" aria-label="Start time" value="${esc(row.start)}">
    <input name="end" required type="time" aria-label="End time" value="${esc(row.end)}">
    <button class="icon remove" type="button" aria-label="Remove shift">${icon('close')}</button>
  </div>`;
};

/** @param {Element} row @returns {Draft} */
export function readDraft(row) {
  /** @param {keyof Draft} name */
  function field(name) {
    const input = row.querySelector(`[name="${name}"]`);
    if (!input) throw new Error('Missing correction field ' + name);
    return /** @type {HTMLInputElement|HTMLSelectElement} */ (input).value;
  }
  return { employeeId: field('employeeId'), date: field('date'), start: field('start'), end: field('end') };
}

/** @param {HTMLDialogElement} detail @param {Draft[]} rows @param {Employee[]} employees */
export function createReviewEditor(detail, rows, employees) {
  const { one: $ } = bindSelectors(detail);
  $('#fix').innerHTML = `<h3>Shift corrections</h3>
          <div class="scroll"><div class="editor">
            <div class="editrow labels"><b>Employee</b><b>Start date</b><b>Start</b><b>End</b></div>
            <div id="rows">${(rows.length ? rows : [{}]).map((row) => rowMarkup(row, employees)).join('')}</div>
          </div></div>
          <button type="button" id="add">${icon('plus')}Add shift</button>
          <p>Submit the full schedule. An earlier end time means the shift ends the next day.</p>`;
  $('#add').onclick = () => $('#rows').insertAdjacentHTML('beforeend', rowMarkup({}, employees));
  $('#rows').onchange = (e) => {
    if (e.target instanceof Element) e.target.classList.remove('invalid');
  };
  $('#rows').onclick = (e) => {
    if (e.target instanceof Element && e.target.closest('.remove')) e.target.closest('.editrow')?.remove();
  };
  return () => [...detail.querySelectorAll('#rows .editrow')].map(readDraft);
}
