import { createWorkspaceStatus } from './shared/workspace-status.js';
import { bindSelectors } from './shared/dom.js';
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
  const calendar = createSchedulePage(document, refresh, schedule);
  const status = createWorkspaceStatus(document, imports, calendar.getWeek);
  const history = createImportHistory(document, refresh, imports);
  const billing = createBilling(document, refresh, billingApi);
  /** @type {import('./shared/navigation.js').Page} */
  let page;
  const detail = createImportController({
    document, window, imports, toast, refresh,
    employees: async (signal) => (await calendar.getWeek(signal)).employees,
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
      const pending = page === 'schedule' ? await calendar.load(signal)
        : page === 'billing' ? await billing.load(signal)
        : await history.load(page === 'review', signal);
      if (signal.aborted) return;
      status.connected();
      void status.updatePending(signal, pending ?? undefined, page === 'review');
    } catch (error) {
      if (signal.aborted) return;
      status.offline(error);
      if (page !== 'review') void status.updatePending(signal, undefined, false);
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
