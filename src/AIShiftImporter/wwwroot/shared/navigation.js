import { bindSelectors } from '../shared/dom.js';
const labels = {
  schedule: 'Schedule',
  review: 'Review queue',
  history: 'Import history',
  billing: 'Billing',
};

/** @typedef {keyof typeof labels} Page */
/** @param {Document} document @param {Window} window @param {(page:Page)=>void} onChange */
export function bindNavigation(document, window, onChange) {
  const { one: $, all } = bindSelectors(document);
  function navigate() {
    const hash = window.location.hash.slice(1);
    const page = Object.hasOwn(labels, hash) ? /** @type {keyof typeof labels} */ (hash) : 'schedule';
    for (const a of all('nav a')) a.classList.toggle('active', a.dataset.page === page);
    $('#schedule').hidden = page !== 'schedule';
    $('#imports').hidden = !['review', 'history'].includes(page);
    $('#billing').hidden = page !== 'billing';
    $('#crumb').textContent = labels[page];
    $('h1').textContent = page === 'schedule' ? 'Shift schedule' : labels[page];
    $('#subtitle').textContent =
      page === 'billing'
        ? 'Model usage across all import attempts, grouped by UTC day.'
        : page === 'review'
          ? 'Resolve incomplete or conflicting shifts before publication.'
          : page === 'history'
            ? 'Inspect uploads, verification steps and decisions.'
            : '';
    document.title = labels[page] + ' · AIShiftImporter';
    onChange(page);
  }

  window.addEventListener('hashchange', navigate);
  navigate();
  return () => window.removeEventListener('hashchange', navigate);
}
