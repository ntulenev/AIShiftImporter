/** @import { HttpClient } from './http-client.js' */
/** @import { BillingPeriod, DailyUsage } from './contracts.js' */

/** @param {HttpClient} http */
export function createBillingApi(http) {
  return {
    /** @param {BillingPeriod} period @param {AbortSignal} [signal] @returns {Promise<DailyUsage[]>} */
    getUsage(period, signal) {
      return http.json('/api/billing?' + new URLSearchParams(period), { signal });
    },
  };
}

/** @typedef {ReturnType<typeof createBillingApi>} BillingApi */
