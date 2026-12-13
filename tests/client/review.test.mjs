import assert from 'node:assert/strict';
import { setImmediate } from 'node:timers/promises';
import test from 'node:test';
import { renderDetail } from '../../src/AIShiftImporter/wwwroot/review.js';

function openReview(overrides = {}) {
  const preview = {};
  const nodes = {
    '#preview': { append() {} },
    '#add': {},
    '#rows': {},
    '#reject': {},
    '#fix': {},
    '.problem': { textContent: '' },
  };
  const events = [];
  renderDetail({
    detail: {
      querySelector: (selector) => nodes[selector],
      querySelectorAll: () => [],
      ownerDocument: { createElement: () => preview },
      close: () => events.push('close'),
    },
    job: {
      id: 'pending', name: 'duty.txt', stage: 'Pending', status: 'failed',
      pending: true, rows: [], trace: [], createdAt: '2026-12-01T10:00:00Z',
    },
    employees: [],
    fetch: async () => new Response('Original note'),
    confirm: () => true,
    isCurrent: () => true,
    request: async () => events.push('submit'),
    toast: (message) => events.push(message),
    refresh: () => events.push('refresh'),
    ...overrides,
  });
  return { preview, events, reject: nodes['#reject'].onclick, problem: nodes['.problem'] };
}

test('a failed download never displays the error response as a source file', async () => {
  const { preview } = openReview({ fetch: async () => new Response('Error page', { status: 500 }) });
  await setImmediate();
  assert.equal(preview.textContent, 'Preview unavailable');
});

test('cancelling a rejection leaves the import untouched', async () => {
  const { reject, events } = openReview({ confirm: () => false });
  await reject();
  assert.deepEqual(events, []);
});

test('a confirmed rejection closes the current review and refreshes the list', async () => {
  const { reject, events } = openReview();
  await reject();
  assert.deepEqual(events, ['submit', 'close', 'File rejected', 'refresh']);
});

test('a late rejection refreshes the list without closing a newer review', async () => {
  let current = true;
  const { reject, events } = openReview({ isCurrent: () => current });
  const response = reject();
  current = false;
  await response;
  assert.deepEqual(events, ['submit', 'refresh']);
});

test('a conflict belongs to the form that submitted it', async () => {
  let current = true;
  const { reject, problem } = openReview({
    isCurrent: () => current,
    request: async () => { throw new Error('Already resolved'); },
  });
  const response = reject();
  current = false;
  await response;
  assert.equal(problem.textContent, '');
  const active = openReview({ request: async () => { throw new Error('Already resolved'); } });
  await active.reject();
  assert.equal(active.problem.textContent, 'Already resolved');
});
