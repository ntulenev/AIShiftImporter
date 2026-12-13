import { readFile, writeFile } from 'node:fs/promises';
import { join } from 'node:path';

const folder = 'evals/reports/gpt-5.4-mini';
const { baseline, live } = JSON.parse(await readFile(join(folder, 'metrics.json'), 'utf8'));
const names = ['Standard CSV', 'Partner CSV', 'Night grid', 'Repeat shifts', 'Single note',
  'Handover', 'Unknown ID', 'Open end', 'Missing legend', 'Image'];
const teal = '#007b71';
const amber = '#99520e';
const blue = '#385792';

function label(x, y, value, size = 17, color = '#17364b', weight = 500, anchor = 'start') {
  return `<text x="${x}" y="${y}" font-size="${size}" font-weight="${weight}" fill="${color}" text-anchor="${anchor}">${value}</text>`;
}

function bar(x, y, width, height, color, radius = 4) {
  return `<rect x="${x}" y="${y}" width="${width}" height="${height}" rx="${radius}" fill="${color}"/>`;
}

async function chart(name, title, height, elements) {
  const svg = [
    `<svg xmlns="http://www.w3.org/2000/svg" width="840" height="${height}" viewBox="0 0 840 ${height}" role="img">`,
    `<title>${title}</title>`,
    bar(0, 0, 840, height, '#f2f7f8', 12),
    '<g font-family="Segoe UI, Arial, sans-serif">',
    label(26, 40, title, 23, '#13384b', 700),
    ...elements, '</g>', '</svg>', '',
  ];
  await writeFile(join(folder, name + '.svg'), svg.join('\n'));
}

const decisions = [
  ['Expected', live.results.map(r => r.expected)],
  ['CSV only', baseline.results.map(r => r.stage)],
  ['CSV + agent', live.results.map(r => r.stage)],
];
async function outcomes(name, title, rows) {
  const cells = [];
  for (const [row, [title, stages]] of rows.entries()) {
    const y = 73 + row * 60;
    cells.push(label(26, y + 29, title, 18, '#17364b', 600));
    for (const [i, stage] of stages.entries()) {
      const x = 170 + i * 58;
      const pass = stage === 'Imported';
      const color = pass ? teal : amber;
      cells.push(bar(x, y, 50, 44, pass ? teal : '#fbe5c6', 7));
      cells.push(label(x + 25, y + 29, String(i + 1).padStart(2, '0'), 18,
        pass ? '#fff' : color, 650, 'middle'));
    }
    cells.push(label(810, y + 29, stages.filter(s => s === 'Imported').length + '/10', 18, teal, 700, 'end'));
  }
  const legend = 86 + rows.length * 60;
  cells.push(bar(26, legend, 18, 18, teal), label(53, legend + 15, 'Published'));
  cells.push(bar(171, legend, 18, 18, '#fbe5c6'), label(198, legend + 15, 'Manual review'));
  cells.push(label(810, legend + 15, 'Each number identifies a document.', 16, '#476577', 400, 'end'));
  await chart(name, title, legend + 44, cells);
}

await outcomes('outcomes', 'Which files reached the calendar?', decisions);

const comparison = [decisions[1], ['Agent v1', decisions[2][1]]];
for (const [sample, name] of [['first', 'V2 first'], ['repeat', 'V2 repeat'], ['validation', 'V2 final']]) {
  const metrics = JSON.parse(await readFile(join(folder, 'v2', sample, 'metrics.json'), 'utf8'));
  comparison.push([name, metrics.live.results.map(r => r.stage)]);
}
comparison.push(decisions[0]);
await outcomes('v2/outcomes', 'Publication decisions for the same ten files', comparison);

const bars = [bar(27, 62, 16, 16, teal), label(50, 76, 'Input'), bar(117, 62, 16, 16, blue),
  label(141, 76, 'Output'), label(808, 76, 'Total tokens', 16, '#476577', 500, 'end')];
const scale = 486 / Math.max(...live.results.map(r => r.total));
for (const [i, row] of live.results.entries()) {
  const y = 105 + i * 36;
  const start = 218;
  const input = Math.round(row.input * scale);
  bars.push(label(26, y + 15, String(i + 1).padStart(2, '0'), 16, '#476577'));
  bars.push(label(61, y + 15, names[i]));
  bars.push(bar(start, y, 486, 18, '#dee9ed', 0));
  bars.push(bar(start, y, input, 18, teal, 0));
  bars.push(bar(start + input, y, Math.round(row.output * scale), 18, blue, 0));
  bars.push(label(808, y + 15, row.total.toLocaleString('en-US'), 17, '#17364b', 600, 'end'));
}
await chart('tokens', 'Token use by document', 475, bars);
