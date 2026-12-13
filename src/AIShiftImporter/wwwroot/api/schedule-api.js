/** @import { HttpClient } from './http-client.js' */
/** @import { Schedule } from './contracts.js' */

/** @param {HttpClient} http */
export function createScheduleApi(http) {
  return {
    /** @param {string} from @param {AbortSignal} [signal] @returns {Promise<Schedule>} */
    getWeek(from, signal) {
      return http.json('/api/schedule?from=' + encodeURIComponent(from), { signal });
    },
  };
}

/** @typedef {ReturnType<typeof createScheduleApi>} ScheduleApi */
