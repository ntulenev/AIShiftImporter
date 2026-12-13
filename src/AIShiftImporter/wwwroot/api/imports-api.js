/** @import { HttpClient } from './http-client.js' */
/** @import { Draft, ImportResponse, Review, Receipt, Settings } from './contracts.js' */
export const pageSize = 50;
const imports = '/api/imports';

/** @param {string} id */
const location = (id) => imports + '/' + encodeURIComponent(id);

/** @param {HttpClient} http */
export function createImportsApi(http) {
  /** @param {string} id @param {Review} decision */
  async function submit(id, decision) {
    await http.request(location(id) + '/review', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(decision),
    });
  }

  return {
    /** @param {File} file @returns {Promise<Receipt>} */
    upload(file) {
      const body = new FormData();
      body.append('file', file);
      return http.json(imports, { method: 'POST', body });
    },
    /** @param {number} offset @param {boolean} pending @param {AbortSignal} [signal] @returns {Promise<ImportResponse[]>} */
    list(offset, pending, signal) {
      return http.json(imports + '?offset=' + offset + '&pending=' + pending, { signal });
    },
    /** @param {string} id @param {AbortSignal} [signal] @returns {Promise<ImportResponse>} */
    getDetails(id, signal) {
      return http.json(location(id), { signal });
    },
    /** @param {string} id */
    sourceUrl(id) {
      return location(id) + '/source';
    },
    /** @param {string} id @param {AbortSignal} [signal] */
    async preview(id, signal) {
      return (await http.request(location(id) + '/source', { signal })).text();
    },
    /** @param {string} id @param {Draft[]} rows */
    approve(id, rows) {
      return submit(id, { reject: false, rows });
    },
    /** @param {string} id */
    reject(id) {
      return submit(id, { reject: true, rows: [] });
    },
    /** @param {AbortSignal} [signal] @returns {Promise<Settings>} */
    settings(signal) {
      return http.json('/api/settings', { signal });
    },
  };
}

/** @typedef {ReturnType<typeof createImportsApi>} ImportsApi */
