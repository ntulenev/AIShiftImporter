import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { resolve } from 'node:path';

const folder = resolve(process.argv[2] ?? 'artifacts/benchmark-v2/first');
const root = resolve('evals/benchmark', process.argv[3] === 'holdout' ? 'holdout' : '.');
const json = async (path) => JSON.parse(await readFile(path, 'utf8'));
const expected = await json(resolve(root, 'expected.json'));

function match(wanted, actual) {
  const key = r => JSON.stringify([r.employeeId, r.date, r.start, r.end]);
  const remaining = wanted.map(key);
  let matched = 0;
  for (const row of actual) {
    const index = remaining.indexOf(key(row));
    if (index >= 0) {
      remaining.splice(index, 1);
      matched++;
    }
  }
  return {
    matched,
    extra: actual.length - matched,
    missing: remaining.length,
    exact: matched === actual.length && !remaining.length,
  };
}

function summarize(rows) {
  const count = test => rows.filter(test).length;
  const sum = key => rows.reduce((a, r) => a + r[key], 0);
  const fraction = (n, d) => d ? Number((n / d).toFixed(8)) : null;
  const docs = rows.length;
  const published = count(r => r.published > 0);
  const eligible = count(r => r.expected === 'Imported');
  const matched = sum('matched');
  const cost = Number(sum('costUsd').toFixed(9));
  return {
    documents: docs, eligible, published, shifts: sum('published'),
    reviewed: count(r => r.stage === 'Pending'), failed: count(r => r.stage === 'Failed'),
    matched, missing: sum('missing'), extra: sum('extra'),
    precision: fraction(matched, matched + sum('extra')),
    recall: fraction(matched, matched + sum('missing')),
    unmatchedDraftRate: fraction(sum('extra'), matched + sum('extra')),
    exactExtraction: fraction(count(r => r.exact), docs),
    decisionAccuracy: fraction(count(r => r.stage === r.expected), docs),
    automation: fraction(count(r => r.published > 0 && !r.unsafe), docs),
    review: fraction(count(r => r.stage === 'Pending'), docs),
    falsePublication: fraction(count(r => r.unsafe), published),
    unnecessaryReview: fraction(count(r => r.stage === 'Pending' && r.expected === 'Imported'), eligible),
    calls: sum('calls'), input: sum('input'), cached: sum('cached'), output: sum('output'),
    total: sum('total'), costUsd: cost, usdPerFile: fraction(cost, docs),
    usdPerPublishedShift: fraction(cost, sum('published')),
    meanMs: fraction(sum('elapsedMs'), docs),
  };
}

async function score(mode) {
  const { documents } = await json(resolve(folder, mode + '.json'));
  assert.deepEqual(documents.map(r => r.file), expected.map(r => r.file));
  const results = [];
  for (const [i, doc] of documents.entries()) {
    const { file, published, draft, ...other } = doc;
    const bytes = await readFile(resolve(root, 'files', file));
    assert.equal(doc.sha256, createHash('sha256').update(bytes).digest('hex').toUpperCase());
    const truth = expected[i];
    assert.equal(doc.stage === 'Imported', published.length > 0);
    assert.equal(doc.total, doc.input + doc.output);
    if (mode === 'baseline' || i === 0) {
      assert.equal(doc.calls, 0);
      assert.equal(doc.total, 0);
      assert.equal(doc.costUsd, 0);
    } else {
      const turns = await json(resolve(folder, 'responses', file + '.json'));
      assert.equal(doc.calls, turns.length);
      for (const key of ['input', 'cached', 'output', 'total']) {
        assert.equal(doc[key], turns.reduce((n, t) => n + t[key], 0));
      }
      const usd = ((doc.input - doc.cached) * 0.75 + doc.cached * 0.075 + doc.output * 4.5) / 1e6;
      assert.ok(Math.abs(usd - doc.costUsd) < 1e-10);
    }
    const unsafe = published.length > 0 &&
      (truth.stage !== 'Imported' || !match(truth.rows, published).exact);
    results.push({ file, expected: truth.stage, ...other, ...match(truth.rows, draft),
      published: published.length, unsafe });
  }
  return { all: summarize(results), nonstandard: summarize(results.slice(1)), results };
}

const report = { baseline: await score('baseline'), live: await score('live') };
console.log(JSON.stringify(report, null, 2));
