import { bindSelectors } from '../shared/dom.js';
import { createTimer } from './polling.js';

/** @param {Document} document @param {AbortSignal} lifetime */
export function createNotifications(document, lifetime) {
  const toast = bindSelectors(document).one('#toast');
  const timer = createTimer(4000);
  lifetime.addEventListener('abort', timer.cancel, { once: true });
  /** @param {string} message */
  return function notify(message) {
    toast.textContent = message;
    toast.hidden = false;
    timer.schedule(() => (toast.hidden = true));
  };
}
