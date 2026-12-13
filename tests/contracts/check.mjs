import examples from './portal.json' with { type: 'json' };

/** @import { Schedule, Receipt, Review, DailyUsage, ImportResponse, Settings } from '../../src/AIShiftImporter/wwwroot/api/contracts.js' */

// JSON module imports widen string literals. Narrow only the discriminants checked by the transport tests.
/** @type {{schedule:Schedule, usage:DailyUsage, settings:Settings, review:Review, receipt:Receipt, details:ImportResponse}} */
export const contracts = {
  ...examples,
  receipt: { ...examples.receipt, status: 'in_progress' },
  details: { ...examples.details, stage: 'Pending', status: 'failed' },
};
