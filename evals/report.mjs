import { readFile } from 'node:fs/promises';

const file = process.argv[2] ?? 'artifacts/evals/offline.json';
const cases = JSON.parse(await readFile(file, 'utf8'));
if (!cases.length) throw new Error('Empty evaluation report');
const sum = (key) => cases.reduce((total, row) => total + row[key], 0);
const ratio = (value, count) => count ? Number((value / count).toFixed(4)) : null;
const published = cases.filter(row => row.published > 0);
const exact = cases.filter(row => row.matches === row.expectedRows && row.matches === row.extracted);
const usageKnown = cases.every(row => Number.isFinite(row.tokens));
const tokens = usageKnown ? sum('tokens') : null;
console.log(JSON.stringify({
  file,
  documents: cases.length,
  exactDocuments: ratio(exact.length, cases.length),
  rowPrecision: ratio(sum('matches'), sum('extracted')),
  rowRecall: ratio(sum('matches'), sum('expectedRows')),
  falsePublicationRate: ratio(published.filter(row => row.falsePublication).length, published.length),
  reviewRate: ratio(cases.filter(row => row.actual === 'Pending').length, cases.length),
  turns: sum('turns'),
  tokens,
  tokensPerPublishedShift: usageKnown ? ratio(tokens, sum('published')) : null,
  totalProcessingMs: sum('elapsedMs'),
}, null, 2));
