/** @param {ParentNode} root */
export function bindSelectors(root) {
  /** @param {string} selector */
  function one(selector) {
    const node = root.querySelector(selector);
    if (!node) throw new Error('Missing element ' + selector);
    return /** @type {HTMLElement} */ (node);
  }

  /** @param {string} selector */
  function all(selector) {
    return /** @type {HTMLElement[]} */ ([...root.querySelectorAll(selector)]);
  }

  return { one, all };
}

/** @param {unknown} reason */
export function message(reason) {
  return reason instanceof Error ? reason.message : 'Request failed. Please try again.';
}
