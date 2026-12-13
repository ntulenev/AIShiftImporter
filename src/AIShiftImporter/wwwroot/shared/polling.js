/** Supersede reads without cancelling any submitted business operation. */
export function createReadScope() {
  /** @type {AbortController|undefined} */
  let active;
  return {
    begin() {
      active?.abort();
      active = new AbortController();
      return active.signal;
    },
    cancel() {
      active?.abort();
    },
  };
}

/** @param {number} delay */
export function createTimer(delay) {
  /** @type {number|undefined} */
  let timer;
  function cancel() {
    clearTimeout(timer);
  }
  return {
    cancel,
    /** @param {()=>void} callback */
    schedule(callback) {
      cancel();
      timer = setTimeout(callback, delay);
    },
  };
}
