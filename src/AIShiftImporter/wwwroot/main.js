import { createHttpClient } from './api/http-client.js';
import { createImportsApi } from './api/imports-api.js';
import { createScheduleApi } from './api/schedule-api.js';
import { createBillingApi } from './api/billing-api.js';
import { createWorkspace } from './workspace.js';

const http = createHttpClient(fetch);
createWorkspace({
  document,
  window,
  imports: createImportsApi(http),
  schedule: createScheduleApi(http),
  billingApi: createBillingApi(http),
});
