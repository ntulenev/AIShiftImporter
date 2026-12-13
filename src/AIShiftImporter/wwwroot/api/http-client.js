/** @param {typeof fetch} send */
export function createHttpClient(send) {
  /** @param {string} url @param {RequestInit} [options] */
  async function request(url, options) {
    const response = await send(url, options);
    if (!response.ok) {
      const problem = await response.json().catch(() => null);
      const reason = typeof problem === 'string' ? problem : problem?.title;
      throw new Error(reason || 'Request failed. Please try again.');
    }
    return response;
  }

  /**
   * @template T
   * @param {string} url
   * @param {RequestInit} [options]
   * @returns {Promise<T>}
   */
  async function json(url, options) {
    return (await request(url, options)).json();
  }

  return { request, json };
}

/** @typedef {ReturnType<typeof createHttpClient>} HttpClient */
