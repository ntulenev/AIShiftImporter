import assert from 'node:assert/strict';
import test from 'node:test';
import { badge, esc, method } from '../../../src/AIShiftImporter/wwwroot/shared/format.js';

test('file names and employee labels are escaped in text and quoted attributes', () => {
  assert.equal(esc(`<a title="O'Neil & team">`), '&lt;a title=&quot;O&#39;Neil &amp; team&quot;&gt;');
  assert.equal(esc(null), '');
  assert.equal(esc(0), '0');
});

test('the UI distinguishes a reviewable import from a terminal failure', () => {
  assert.match(badge('Pending'), />Needs review</);
  assert.match(badge('Failed'), />Failed</);
  assert.match(badge('Rejected'), />Rejected</);
  assert.match(badge('Processing'), />Processing</);
  assert.match(badge('Imported'), />Imported</);
});

test('history labels identify the reader, operator or worker and mark only AI calls', () => {
  assert.equal(method(''), 'Queued');
  assert.equal(method('csv'), 'CSV reader');
  assert.equal(method('manual'), 'Manual');
  assert.equal(method('file'), 'File reader');
  assert.equal(method('worker'), 'Worker');
  assert.match(method('agent'), /<svg.*<\/svg>AI agent$/);
});
