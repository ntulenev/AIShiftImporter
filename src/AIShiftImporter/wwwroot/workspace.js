import { bindSelectors, message } from './shared/dom.js';
import { createReadScope, createTimer } from './shared/polling.js';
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
  const lifetime = new AbortController();
  const reads = createReadScope();
  const timer = createTimer(15000);
  const toast = createNotifications(document, lifetime.signal);
  const calendar = createSchedulePage(document, refresh);
  const history = createImportHistory(document, refresh);
  const billing = createBilling(document, refresh);
  /** @type {import('./shared/navigation.js').Page} */
  let page;
  /** @type {import('./api/contracts.js').Employee[]} */
  let staff = [];
  const detail = createImportController({
    document, window, imports, toast, refresh,
    employees: () => staff,
    jump(day) {
      calendar.jump(day);
      if (page === 'schedule') refresh();
      else window.location.hash = 'schedule';
    },
  });
  const uploading = bindUpload(document, imports, refresh, detail.open, lifetime.signal);

  async function refresh() {
    if (lifetime.signal.aborted) return;
    timer.cancel();
    const signal = reads.begin();
    try {
      const [week, jobs, usage] = await Promise.all([
        schedule.getWeek(calendar.from(), signal),
        page === 'history' || page === 'review' ? imports.list(history.offset(), page === 'review', signal) : null,
        page === 'billing' ? billingApi.getUsage(billing.period(), signal) : null,
      ]);
      if (signal.aborted) return;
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
      if (signal.aborted) return;
      history.restore();
      $('#error').textContent = message(e);
      $('#error').hidden = false;
      $('#connection').textContent = 'Offline';
      $('#connection').className = '';
    } finally {
      if (!signal.aborted) timer.schedule(poll);
    }
  }

  function poll() {
    if (document.hidden || detail.isOpen() || uploading()) timer.schedule(poll);
    else refresh();
  }

  document.addEventListener('click', (event) => {
    if (!(event.target instanceof Element)) return;
    const id = event.target.closest('[data-id]')?.getAttribute('data-id');
    if (id) detail.open(id);
    if (event.target.closest('#upload, #guide')) detail.cancel();
    if (event.target.closest('.close')) event.target.closest('dialog')?.close();
  }, { signal: lifetime.signal });
  $('#refresh').onclick = () => {
    refresh();
    $('#refresh svg').animate([{ transform: 'rotate(360deg)' }], 400);
  };
  $('#guide').onclick = () => (/** @type {HTMLDialogElement} */ ($('#help'))).showModal();
  const unbind = bindNavigation(document, window, (next) => {
    detail.cancel();
    page = next;
    history.reset();
    refresh();
  });

  window.addEventListener('pagehide', (event) => {
    if (event.persisted) return;
    lifetime.abort();
    unbind();
    timer.cancel();
    reads.cancel();
    detail.cancel();
  }, { signal: lifetime.signal });
}
