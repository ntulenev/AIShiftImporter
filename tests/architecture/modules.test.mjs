import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { dirname, relative, resolve, sep } from 'node:path';
import test from 'node:test';
import ts from 'typescript';

const root = resolve('src/AIShiftImporter/wwwroot');
const modules = readdirSync(root, { recursive: true }).filter(file => file.endsWith('.js'));
const pages = ['schedule', 'billing', 'imports'];
const allowed = {
  'main.js': ['api', 'workspace.js'],
  'workspace.js': ['api', 'shared', ...pages],
  api: ['api'],
  shared: ['api', 'shared'],
  ...Object.fromEntries(pages.map(page => [page, [page, 'api', 'shared']])),
};

function dependencies(file) {
  const path = resolve(root, file);
  const source = readFileSync(path, 'utf8');
  return ts.preProcessFile(source, true, true).importedFiles.map(({ fileName }) =>
    relative(root, resolve(dirname(path), fileName)));
}

test('browser pages depend only on their own modules, shared services and the API', () => {
  const visiting = new Set();
  const visited = new Set();
  function visit(file) {
    if (visited.has(file)) return;
    assert.ok(!visiting.has(file), 'Circular dependency: ' + [...visiting, file].join(' -> '));
    visiting.add(file);
    const layer = file.split(sep)[0];
    assert.ok(allowed[layer], 'Unclassified module: ' + file);
    for (const target of dependencies(file)) {
      assert.ok(modules.includes(target), 'Unknown module: ' + target);
      assert.ok(allowed[layer].includes(target.split(sep)[0]), file + ' imports ' + target);
      visit(target);
    }
    visiting.delete(file);
    visited.add(file);
  }
  modules.forEach(visit);
});
