import { bindSelectors } from '../shared/dom.js';

/** @param {Document} document */
export function createNotifications(document) {
  const { one: $ } = bindSelectors(document);
  /** @type {number|undefined} */
  let toastTimer;
  /** @param {string} message */
  function toast(message) {
    clearTimeout(toastTimer);
    $('#toast').textContent = message;
    $('#toast').hidden = false;
    toastTimer = setTimeout(() => ($('#toast').hidden = true), 4000);
  }

  return toast;
}
