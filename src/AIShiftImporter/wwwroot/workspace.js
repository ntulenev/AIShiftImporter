import { bindSelectors, message } from './shared/dom.js';
import { icon } from './shared/icons.js';
import { bindNavigation } from './shared/navigation.js';
import { createNotifications } from './shared/notifications.js';
import { createSchedulePage } from './schedule/schedule-page.js';
import { createImportHistory } from './imports/import-history.js';
import { createImportController } from './imports/import-controller.js';
import { bindUpload } from './imports/import-upload.js';
import { createBilling } from './billing/billing-page.js';

/** @import { ImportsApi } from './api/imports-api.js' */
/** @import { ScheduleApi } from './api/schedule-api.js' */
/** @import { BillingApi } from './api/billing-api.js' */
/** @param {{document:Document, window:Window, imports:ImportsApi, schedule:ScheduleApi, billingApi:BillingApi}} options */
export function createWorkspace({ document, window, imports, schedule, billingApi }) {
  const { one: $, all } = bindSelectors(document);
  for (const mark of all('[data-icon]')) mark.outerHTML = icon(mark.dataset.icon ?? '');
  const toast = createNotifications(document);
  const calendar = createSchedulePage(document, refresh);
  const history = createImportHistory(document, refresh);
  const billing = createBilling(document, refresh);
  /** @type {import('./shared/navigation.js').Page} */
  let page;
  /** @type {import('./api/contracts.js').Employee[]} */
  let staff = [];
  let generation = 0;
  const detail = createImportController({
    document, window, imports, toast, refresh,
    employees: () => staff,
    jump(day) {
      calendar.jump(day);
      window.location.hash = 'schedule';
      refresh();
    },
  });
  const uploading = bindUpload(document, imports, refresh, detail.open);

  async function refresh() {
    const current = ++generation;
    try {
      const [week, jobs, usage] = await Promise.all([
        schedule.getWeek(calendar.from()),
        page === 'history' || page === 'review' ? imports.list(history.offset(), page === 'review') : null,
        page === 'billing' ? billingApi.getUsage(billing.period()) : null,
      ]);
      if (current !== generation) return;
      staff = week.employees;
      $('#pending').textContent = String(week.pending);
      $('#pending').hidden = !week.pending;
      if (usage) billing.render(usage);
      else if (jobs) history.render(jobs, page === 'review');
      else calendar.render(week);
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

  document.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return;
    const id = event.target.closest('[data-id]')?.getAttribute('data-id');
    if (id) detail.open(id);
    if (event.target.closest('.close')) event.target.closest('dialog')?.close();
  });
  $('#refresh').onclick = () => {
    refresh();
    $('#refresh svg').animate([{ transform: 'rotate(360deg)' }], 400);
  };
  $('#guide').onclick = () => (/** @type {HTMLDialogElement} */ ($('#help'))).showModal();
  setInterval(() => {
    if (!document.hidden && !detail.isOpen() && !uploading()) refresh();
  }, 15000);
  bindNavigation(document, window, (next) => {
    page = next;
    history.reset();
    refresh();
  });
}
