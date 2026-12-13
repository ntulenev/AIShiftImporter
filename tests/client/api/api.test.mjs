import assert from 'node:assert/strict';
import test from 'node:test';
import { createHttpClient } from '../../../src/AIShiftImporter/wwwroot/api/http-client.js';
import { createImportsApi } from '../../../src/AIShiftImporter/wwwroot/api/imports-api.js';
import { createScheduleApi } from '../../../src/AIShiftImporter/wwwroot/api/schedule-api.js';
import { createBillingApi } from '../../../src/AIShiftImporter/wwwroot/api/billing-api.js';
import examples from '../../contracts/portal.json' with { type: 'json' };

test('submission sends the original file as the only form field and preserves the receipt', async () => {
  const file = new File(['Night shift'], 'shift.txt');
  const http = createHttpClient(async (url, options) => {
    assert.equal(url, '/api/imports');
    assert.equal(options.method, 'POST');
    assert.deepEqual([...options.body.keys()], ['file']);
    assert.equal(options.body.get('file'), file);
    return Response.json(examples.receipt, { status: 202 });
  });
  assert.deepEqual(await createImportsApi(http).upload(file), examples.receipt);
});

test('both review actions accept a 204 with no body and use the exact review schema', async () => {
  const decisions = [];
  const imports = createImportsApi(createHttpClient(async (url, options) => {
    assert.equal(url, '/api/imports/job/review');
    assert.equal(options.method, 'POST');
    assert.equal(options.headers['Content-Type'], 'application/json');
    decisions.push(JSON.parse(options.body));
    return new Response(null, { status: 204 });
  }));
  await imports.approve('job', examples.review.rows);
  await imports.reject('job');
  assert.deepEqual(decisions, [examples.review, { reject: true, rows: [] }]);
});

test('read operations forward cancellation signals and encode identifiers', async () => {
  const { signal } = new AbortController();
  const urls = [];
  const http = createHttpClient(async (url, options) => {
    assert.equal(options.signal, signal);
    urls.push(url);
    return Response.json([]);
  });
  const imports = createImportsApi(http);
  await imports.list(50, true, signal);
  await imports.getDetails('a/b', signal);
  await imports.preview('a/b', signal);
  await imports.settings(signal);
  await createScheduleApi(http).getWeek('2026-12-14', signal);
  await createBillingApi(http).getUsage({ from: '2026-11-18', to: '2026-12-17' }, signal);
  assert.deepEqual(urls, [
    '/api/imports?offset=50&pending=true', '/api/imports/a%2Fb', '/api/imports/a%2Fb/source',
    '/api/settings', '/api/schedule?from=2026-12-14', '/api/billing?from=2026-11-18&to=2026-12-17',
  ]);
});

test('HTTP errors distinguish validation strings, problem details and unreadable responses', async () => {
  for (const [response, message] of [
    [Response.json('Overlapping shifts', { status: 409 }), 'Overlapping shifts'],
    [Response.json({ title: 'Bad file' }, { status: 400 }), 'Bad file'],
    [new Response('<html>', { status: 502 }), 'Request failed. Please try again.'],
  ]) {
    const client = createHttpClient(async () => response);
    await assert.rejects(client.json('/api'), { message });
  }
});
