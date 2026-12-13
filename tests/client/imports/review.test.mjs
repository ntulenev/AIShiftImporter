import assert from 'node:assert/strict';
import { setImmediate } from 'node:timers/promises';
import test from 'node:test';
import { createReviewController } from '../../../src/AIShiftImporter/wwwroot/imports/review-controller.js';
import { showSource } from '../../../src/AIShiftImporter/wwwroot/imports/source-preview.js';
import { readDraft } from '../../../src/AIShiftImporter/wwwroot/imports/review-editor.js';

import { createHttpClient } from '../../../src/AIShiftImporter/wwwroot/api/http-client.js';
import { createImportsApi } from '../../../src/AIShiftImporter/wwwroot/api/imports-api.js';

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
  const { fetch = async () => new Response('Original note'),
    request = async () => events.push('submit'), ...rest } = overrides;
  const detail = {
    querySelector: (selector) => nodes[selector],
    querySelectorAll: () => [],
    ownerDocument: { createElement: () => preview },
    close: () => events.push('close'),
  };
  const imports = { ...createImportsApi(createHttpClient(fetch)), reject: request, approve: request };
  showSource(detail, { id: 'pending', name: 'duty.txt' }, imports, new AbortController().signal);
  const bindReview = createReviewController({
    imports,
    confirm: rest.confirm ?? (() => true),
    toast: (message) => events.push(message),
    refresh: () => events.push('refresh'),
  });
  bindReview(detail, 'pending', () => [], rest.isCurrent ?? (() => true));
  return { preview, events, reject: nodes['#reject'].onclick, problem: nodes['.problem'] };
}

test('a failed download never displays the error response as a source file', async () => {
  const { preview } = openReview({ fetch: async () => new Response('Error page', { status: 500 }) });
  await setImmediate();
  assert.equal(preview.textContent, 'Preview unavailable');
});

test('the preview truncates only text beyond the 8,000 character limit', async () => {
  const text = 'a'.repeat(8000);
  const exact = openReview({ fetch: async () => new Response(text) });
  const long = openReview({ fetch: async () => new Response(text + 'b') });
  await setImmediate();
  assert.equal(exact.preview.textContent, text);
  assert.equal(long.preview.textContent, text + '…');
});

test('a failed preview request still lets the operator reject the file', async () => {
  const { preview, events, reject } = openReview({ fetch: async () => { throw new Error('Offline'); } });
  await setImmediate();
  assert.equal(preview.textContent, 'Preview unavailable');
  await reject();
  assert.deepEqual(events, ['submit', 'close', 'File rejected', 'refresh']);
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

test('corrections use named fields regardless of DOM order', () => {
  const draft = { end: '08:00', start: '20:00', date: '2026-12-19', employeeId: 'E104' };
  const inputs = new Map(Object.entries(draft).map(([name, value]) => [`[name="${name}"]`, { value }]));
  assert.deepEqual(readDraft({ querySelector: selector => inputs.get(selector) }), draft);
});

test('duplicate submissions share a single pending decision', async () => {
  const { reject, events } = openReview();
  await Promise.all([reject(), reject()]);
  assert.deepEqual(events, ['submit', 'close', 'File rejected', 'refresh']);
});
